"""60Hz Mesh-Deformed Motion Auditor, Triangle-Inversion Scanner, Floor-Landing Calibrator
& Visual Pose Contact Sheet Renderer for all 3 Overgrowth Hanging Rigs.

Validates BOTH `out/<name>/frames.pkl` (`sim`) AND `STS2_Things/animations/monsters/<name>/<name>.spjson`
(`spjson`) across every 60Hz frame, including:
- Weighted & unweighted Spine 4.2 mesh `deform` vertex offsets
- Stepped `drawOrder` timelines and `attachment` (`slot_att`) timelines
- Multi-skin resolution (`default` + `moss` on `hanging_worm`)
- Deformed triangle inversions, negative/collapsed scales (`min_scale > 0.08`)
- `idle_loop` loop closure (`pos`, `rot`, `deform`) & rest-pose boundary continuity
- `tail_tip` / `stem_tip` branch pinning drift in hanging clips
- `die` final floor landing (`min_y` vs `TARGET_FLOOR_Y = -hang_h / scale`, `<= 4px`)
- Expanded 4x9 high-resolution contact sheet -> `out/hanging_rigs_pose_audit.jpg`
"""
from __future__ import annotations

import json
import pickle
import re
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from rigkit import Skel

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
PARTS_ROOT = HERE / 'parts'
OUT_ROOT = HERE / 'out'
ANIM_DEST = ROOT / 'STS2_Things/animations/monsters'
SCENES_DEST = ROOT / 'scenes/creature_visuals'
AUDIT_JPG = OUT_ROOT / 'hanging_rigs_pose_audit.jpg'
AUDIT_JPG.parent.mkdir(parents=True, exist_ok=True)

REQUIRED_ANIMS = ('idle_loop', 'attack', 'cast', 'hurt', 'die', 'summon', 'power_up', 'revive')

MONSTER_CFG = {
    'hanging_worm': dict(
        scale=0.26,
        hang_h=456.0,
        glow_alpha=0.88,
        skins=['default', 'moss'],
        root_bone='tail_tip',
        tip_bone='tail_tip',
        hanging_clips=('idle_loop', 'attack', 'cast', 'power_up', 'hurt'),
        rest_both_clips=('attack', 'cast', 'power_up', 'hurt'),
        rest_start_clips=('die',),
        rest_end_clips=('summon', 'revive'),
        extra_anims=(),
        attack_specs={'attack': (1.35, [('hit', 0.50), ('hit_2', 0.66), ('hit_3', 0.82)])},
    ),
    'hanging_cocoon': dict(
        scale=0.27,
        hang_h=466.0,
        glow_alpha=0.88,
        skins=['default'],
        root_bone='stem_tip',
        tip_bone='stem_tip',
        hanging_clips=('idle_loop', 'attack', 'cast', 'power_up', 'hurt'),
        rest_both_clips=('attack', 'cast', 'power_up', 'hurt'),
        rest_start_clips=('die',),
        rest_end_clips=('summon', 'revive'),
        extra_anims=(),
        attack_specs={'attack': (1.20, [('hit', 0.58)])},
    ),
    'bloodwing_moth': dict(
        scale=0.32,
        hang_h=466.0,
        glow_alpha=0.90,
        skins=['default'],
        root_bone='thorax',
        tip_bone='tail_tip',
        hanging_clips=('idle_loop', 'attack', 'attack_razor', 'cast', 'power_up', 'hurt'),
        rest_both_clips=('attack', 'attack_razor', 'cast', 'power_up', 'hurt'),
        rest_start_clips=('die',),
        rest_end_clips=('summon', 'revive'),
        extra_anims=('attack_razor',),
        attack_specs={
            'attack': (1.42, [('hit', 0.44), ('hit_2', 0.64), ('hit_3', 0.84)]),
            'attack_razor': (1.20, [('hit', 0.48)]),
        },
    ),
}


def _clamp(v: float, lo: float = 0.0, hi: float = 1.0) -> float:
    return max(lo, min(hi, float(v)))


def _parse_hex_rgba(s: str) -> tuple[float, float, float, float]:
    s = s.strip().lstrip('#')
    if len(s) == 6:
        s += 'ff'
    return tuple(int(s[i:i + 2], 16) / 255.0 for i in (0, 2, 4, 6))


def _eval_scalar_curve(arr: list[dict], field: str, default: float, t: float) -> float:
    if not arr:
        return default
    t0 = float(arr[0].get('time', 0.0))
    if t <= t0:
        return float(arr[0].get(field, default))
    for i in range(len(arr) - 1):
        ka, kb = arr[i], arr[i + 1]
        ta = float(ka.get('time', 0.0))
        tb = float(kb.get('time', 0.0))
        if t <= tb:
            va = float(ka.get(field, default))
            if ka.get('curve') == 'stepped' or tb - ta <= 1e-12:
                return va
            vb = float(kb.get(field, default))
            u = (t - ta) / (tb - ta)
            return va + (vb - va) * u
    return float(arr[-1].get(field, default))


def _eval_rgba_curve(arr: list[dict], default_col: tuple[float, float, float, float], t: float) -> tuple[float, float, float, float]:
    if not arr:
        return default_col
    t0 = float(arr[0].get('time', 0.0))
    if t <= t0:
        return _parse_hex_rgba(arr[0]['color'])
    for i in range(len(arr) - 1):
        ka, kb = arr[i], arr[i + 1]
        ta = float(ka.get('time', 0.0))
        tb = float(kb.get('time', 0.0))
        if t <= tb:
            ca = _parse_hex_rgba(ka['color'])
            if ka.get('curve') == 'stepped' or tb - ta <= 1e-12:
                return ca
            cb = _parse_hex_rgba(kb['color'])
            u = (t - ta) / (tb - ta)
            return tuple(ca[j] + (cb[j] - ca[j]) * u for j in range(4))
    return _parse_hex_rgba(arr[-1]['color'])


def _eval_stepped(arr: list[dict], t: float, tol: float = 6e-5) -> dict | None:
    if not arr:
        return None
    if t + tol < float(arr[0].get('time', 0.0)):
        return None
    chosen = arr[0]
    for k in arr[1:]:
        if float(k.get('time', 0.0)) <= t + tol:
            chosen = k
        else:
            break
    return chosen


def decode_spine_draw_order(setup_slots: list[str], offsets: list[dict] | None) -> list[str]:
    """Decode Spine 4.2 DrawOrderTimeline `offsets` using the official Spine runtime algorithm."""
    if not offsets:
        return list(setup_slots)
    n = len(setup_slots)
    s_idx = {s: i for i, s in enumerate(setup_slots)}
    draw_order = [-1] * n
    unchanged = [0] * (n - len(offsets))
    orig = 0
    unc = 0
    prev_si = -1
    for off in offsets:
        sname = off['slot']
        if sname not in s_idx:
            raise ValueError(f'drawOrder references unknown slot {sname!r}')
        si = s_idx[sname]
        if si <= prev_si:
            raise ValueError(f'drawOrder offsets not strictly ascending by setup index at {sname!r}')
        prev_si = si
        while orig != si:
            unchanged[unc] = orig
            unc += 1
            orig += 1
        dst = orig + int(off['offset'])
        if dst < 0 or dst >= n or draw_order[dst] != -1:
            raise ValueError(f'drawOrder invalid destination {dst} for slot {sname!r}')
        draw_order[dst] = orig
        orig += 1
    while orig < n:
        unchanged[unc] = orig
        unc += 1
        orig += 1
    for i in range(n - 1, -1, -1):
        if draw_order[i] == -1:
            unc -= 1
            draw_order[i] = unchanged[unc]
    return [setup_slots[i] for i in draw_order]


class PreparedMesh:
    """Precomputed vectorized skinning & Spine deform buffers for fast 60Hz evaluation."""

    def __init__(self, rig: dict, sk: Skel, mesh_entry: dict | None = None, sp_att: dict | None = None,
                 slot_bone: str | None = None, bone_names: list[str] | None = None):
        ox0, oy0 = rig['origin']
        if mesh_entry is not None and not mesh_entry.get('unweighted', False):
            world = np.asarray(mesh_entry['world'], dtype=np.float64)
            wts = mesh_entry['wts']
            self.n_verts = len(world)
            self.weighted = True
            vert_idx: list[int] = []
            bone_names_flat: list[str] = []
            lx0: list[float] = []
            ly0: list[float] = []
            w_flat: list[float] = []
            for vi, (p, wl) in enumerate(zip(world, wts)):
                sx_all = float(p[0]) - ox0
                sy_all = oy0 - float(p[1])
                for b, w in wl:
                    bx, by = sk.setup[b]
                    vert_idx.append(vi)
                    bone_names_flat.append(b)
                    lx0.append(sx_all - bx)
                    ly0.append(sy_all - by)
                    w_flat.append(float(w))
            self.n_stream_pairs = len(vert_idx)
            self.vert_idx = np.asarray(vert_idx, dtype=np.int32)
            self.bone_ids = np.asarray([sk.idx[b] for b in bone_names_flat], dtype=np.int32)
            self.lx0 = np.asarray(lx0, dtype=np.float64)
            self.ly0 = np.asarray(ly0, dtype=np.float64)
            self.w_flat = np.asarray(w_flat, dtype=np.float64)
        elif sp_att is not None:
            uvs = sp_att['uvs']
            verts = sp_att['vertices']
            self.n_verts = len(uvs) // 2
            if len(verts) == len(uvs):
                assert slot_bone is not None, 'Unweighted mesh requires slot_bone'
                self.weighted = False
                v_arr = np.asarray(verts, dtype=np.float64).reshape(self.n_verts, 2)
                self.n_stream_pairs = self.n_verts
                self.vert_idx = np.arange(self.n_verts, dtype=np.int32)
                self.bone_ids = np.full(self.n_verts, sk.idx[slot_bone], dtype=np.int32)
                self.lx0 = v_arr[:, 0]
                self.ly0 = v_arr[:, 1]
                self.w_flat = np.ones(self.n_verts, dtype=np.float64)
            else:
                assert bone_names is not None, 'Weighted sp_att requires bone_names'
                self.weighted = True
                vert_idx = []
                bone_ids = []
                lx0 = []
                ly0 = []
                w_flat = []
                idx = 0
                for vi in range(self.n_verts):
                    cnt = int(verts[idx])
                    idx += 1
                    for _ in range(cnt):
                        bi = int(verts[idx])
                        vert_idx.append(vi)
                        bone_ids.append(sk.idx[bone_names[bi]])
                        lx0.append(float(verts[idx + 1]))
                        ly0.append(float(verts[idx + 2]))
                        w_flat.append(float(verts[idx + 3]))
                        idx += 4
                self.n_stream_pairs = len(vert_idx)
                self.vert_idx = np.asarray(vert_idx, dtype=np.int32)
                self.bone_ids = np.asarray(bone_ids, dtype=np.int32)
                self.lx0 = np.asarray(lx0, dtype=np.float64)
                self.ly0 = np.asarray(ly0, dtype=np.float64)
                self.w_flat = np.asarray(w_flat, dtype=np.float64)
        else:
            # Unweighted mesh from rig_static entry
            assert mesh_entry is not None and slot_bone is not None
            world = np.asarray(mesh_entry['world'], dtype=np.float64)
            self.n_verts = len(world)
            self.weighted = False
            bx, by = sk.setup[slot_bone]
            self.n_stream_pairs = self.n_verts
            self.vert_idx = np.arange(self.n_verts, dtype=np.int32)
            self.bone_ids = np.full(self.n_verts, sk.idx[slot_bone], dtype=np.int32)
            self.lx0 = (world[:, 0] - ox0) - bx
            self.ly0 = (oy0 - world[:, 1]) - by
            self.w_flat = np.ones(self.n_verts, dtype=np.float64)

    def evaluate(
        self,
        W_stack: np.ndarray,
        deform_verts: np.ndarray | None = None,
        deform_stream: np.ndarray | None = None,
    ) -> np.ndarray:
        lx = self.lx0
        ly = self.ly0
        if deform_stream is not None:
            ds = np.asarray(deform_stream, dtype=np.float64).reshape(self.n_stream_pairs, 2)
            lx = lx + ds[:, 0]
            ly = ly + ds[:, 1]
        elif deform_verts is not None:
            dv = np.asarray(deform_verts, dtype=np.float64)
            lx = lx + dv[self.vert_idx, 0]
            ly = ly + dv[self.vert_idx, 1]

        M = W_stack[self.bone_ids]
        ex = self.w_flat * (M[:, 0, 0] * lx + M[:, 0, 1] * ly + M[:, 0, 2])
        ey = self.w_flat * (M[:, 1, 0] * lx + M[:, 1, 1] * ly + M[:, 1, 2])
        if self.weighted:
            wx = np.bincount(self.vert_idx, weights=ex, minlength=self.n_verts)
            wy = np.bincount(self.vert_idx, weights=ey, minlength=self.n_verts)
            return np.column_stack([wx, wy]).astype(np.float32)
        return np.column_stack([ex, ey]).astype(np.float32)


def _world_stack(sk: Skel, Wm: dict[str, np.ndarray]) -> np.ndarray:
    W_stack = np.empty((len(sk.bones), 3, 3), dtype=np.float64)
    for bname, idx in sk.idx.items():
        W_stack[idx] = Wm[bname]
    return W_stack


def deform_mesh(
    rig: dict,
    sk: Skel,
    mesh_entry: dict,
    Wm: dict[str, np.ndarray],
    deform_verts: np.ndarray | None = None,
    deform_stream: np.ndarray | None = None,
    *,
    prepared: PreparedMesh | None = None,
    sp_att: dict | None = None,
    slot_bone: str | None = None,
    bone_names: list[str] | None = None,
) -> np.ndarray:
    """Evaluate skinned + Spine-deformed world coordinates for a mesh attachment.

    Supports BOTH `frames.pkl` per-vertex `(N, 2)` offsets (`deform_verts`) AND Spine 4.2
    weighted/unweighted deform flat streams (`deform_stream`).
    """
    if prepared is not None:
        return prepared.evaluate(_world_stack(sk, Wm), deform_verts=deform_verts, deform_stream=deform_stream)

    if sp_att is not None and len(sp_att['vertices']) == len(sp_att['uvs']):
        # Unweighted single-bone mesh: (dx, dy) applies in slot_bone local space before Wm[slot_bone]
        assert slot_bone is not None
        M = Wm[slot_bone]
        verts = np.asarray(sp_att['vertices'], dtype=np.float64).reshape(-1, 2)
        if deform_stream is not None:
            d = np.asarray(deform_stream, dtype=np.float64).reshape(-1, 2)
        elif deform_verts is not None:
            d = np.asarray(deform_verts, dtype=np.float64)
        else:
            d = np.zeros_like(verts)
        lx = verts[:, 0] + d[:, 0]
        ly = verts[:, 1] + d[:, 1]
        wx = M[0, 0] * lx + M[0, 1] * ly + M[0, 2]
        wy = M[1, 0] * lx + M[1, 1] * ly + M[1, 2]
        return np.column_stack([wx, wy]).astype(np.float32)

    if sp_att is not None:
        # Weighted mesh directly from spjson attachment
        assert bone_names is not None
        verts = sp_att['vertices']
        n_verts = len(sp_att['uvs']) // 2
        pts = np.empty((n_verts, 2), dtype=np.float32)
        idx = 0
        s_idx = 0
        for vi in range(n_verts):
            cnt = int(verts[idx])
            idx += 1
            wx = wy = 0.0
            for _ in range(cnt):
                bi = int(verts[idx])
                lx0 = float(verts[idx + 1])
                ly0 = float(verts[idx + 2])
                w = float(verts[idx + 3])
                idx += 4
                if deform_stream is not None:
                    dx_i = float(deform_stream[s_idx])
                    dy_i = float(deform_stream[s_idx + 1])
                elif deform_verts is not None:
                    dx_i = float(deform_verts[vi, 0])
                    dy_i = float(deform_verts[vi, 1])
                else:
                    dx_i = dy_i = 0.0
                s_idx += 2
                M = Wm[bone_names[bi]]
                lx = lx0 + dx_i
                ly = ly0 + dy_i
                wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
                wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
            pts[vi, 0] = wx
            pts[vi, 1] = wy
        return pts

    ox0, oy0 = rig['origin']
    pts = []
    s_idx = 0
    for vi, (p, wl) in enumerate(zip(mesh_entry['world'], mesh_entry['wts'])):
        sx_all = p[0] - ox0
        sy_all = oy0 - p[1]
        wx = wy = 0.0
        for b, w in wl:
            bx, by = sk.setup[b]
            if deform_stream is not None:
                dx_i = float(deform_stream[s_idx])
                dy_i = float(deform_stream[s_idx + 1])
            elif deform_verts is not None:
                dx_i = float(deform_verts[vi, 0])
                dy_i = float(deform_verts[vi, 1])
            else:
                dx_i = dy_i = 0.0
            s_idx += 2
            lx = sx_all - bx + dx_i
            ly = sy_all - by + dy_i
            M = Wm[b]
            wx += w * (M[0, 0] * lx + M[0, 1] * ly + M[0, 2])
            wy += w * (M[1, 0] * lx + M[1, 1] * ly + M[1, 2])
        pts.append((wx, wy))
    return np.array(pts, dtype=np.float32)


def _stream_len_for_sp_att(sp_att: dict) -> int:
    uvs = sp_att['uvs']
    verts = sp_att['vertices']
    if len(verts) == len(uvs):
        return len(uvs)
    n_verts = len(uvs) // 2
    idx = 0
    pairs = 0
    for _ in range(n_verts):
        cnt = int(verts[idx])
        pairs += cnt
        idx += 1 + 4 * cnt
    return pairs * 2


def _eval_deform_timeline(keys: list[dict], n_stream: int, t: float) -> np.ndarray:
    def _unpack(k: dict) -> np.ndarray:
        arr = k.get('vertices')
        if not arr:
            return np.zeros(n_stream, dtype=np.float64)
        out = np.zeros(n_stream, dtype=np.float64)
        off = int(k.get('offset', 0))
        out[off:off + len(arr)] = arr
        return out

    if not keys:
        return np.zeros(n_stream, dtype=np.float64)
    t0 = float(keys[0].get('time', 0.0))
    if t <= t0:
        return _unpack(keys[0])
    for i in range(len(keys) - 1):
        ka, kb = keys[i], keys[i + 1]
        ta = float(ka.get('time', 0.0))
        tb = float(kb.get('time', 0.0))
        if t <= tb:
            va = _unpack(ka)
            if ka.get('curve') == 'stepped' or tb - ta <= 1e-12:
                return va
            vb = _unpack(kb)
            u = (t - ta) / (tb - ta)
            return va + (vb - va) * u
    return _unpack(keys[-1])


class SpJsonEvaluator:
    """Indexed Spine 4.2 `.spjson` evaluator (bones, rgba, attachment, deform, drawOrder)."""

    def __init__(self, sp_data: dict):
        self.sp = sp_data
        self.setup_slots = [sl['name'] for sl in sp_data['slots']]
        self.slot_defaults = {
            sl['name']: (
                _parse_hex_rgba(sl.get('color', 'ffffffff')),
                sl.get('attachment'),
            )
            for sl in sp_data['slots']
        }
        self.skins: dict[str, dict] = {s['name']: s.get('attachments', {}) for s in sp_data.get('skins', [])}
        self.stream_lens: dict[tuple[str, str, str], int] = {}
        for sk_name, sk_atts in self.skins.items():
            for sname, att_map in sk_atts.items():
                for aname, att in att_map.items():
                    if att.get('type', 'region') == 'mesh':
                        self.stream_lens[(sk_name, sname, aname)] = _stream_len_for_sp_att(att)

    def resolve_attachment(self, skin: str, sname: str, att_name: str | None) -> tuple[str, dict | None, str, str]:
        """Follow Spine 4.2 skin fallback & linkedmesh rules for `(skin, slot, attachmentName)`."""
        if not att_name:
            return ('default', None, '', '')
        owner_skin = skin
        att = self.skins.get(skin, {}).get(sname, {}).get(att_name)
        if att is None and skin != 'default':
            owner_skin = 'default'
            att = self.skins.get('default', {}).get(sname, {}).get(att_name)
        if att is None:
            return (owner_skin, None, '', '')
        if att.get('type') == 'linkedmesh':
            if not att.get('deform', True):
                return (owner_skin, att, '', '')
            tl_skin = att.get('skin', 'default')
            tl_att = att.get('parent', att_name)
            return (owner_skin, att, tl_skin, tl_att)
        return (owner_skin, att, owner_skin, att_name)

    def eval_pose(self, anim_name: str, t: float, skin: str = 'default') -> dict:
        anim_data = self.sp['animations'][anim_name]
        pose: dict[str, tuple[float, ...]] = {}
        for bname, tl in anim_data.get('bones', {}).items():
            r = _eval_scalar_curve(tl['rotate'], 'value', 0.0, t) if 'rotate' in tl else 0.0
            dx = _eval_scalar_curve(tl['translate'], 'x', 0.0, t) if 'translate' in tl else 0.0
            dy = _eval_scalar_curve(tl['translate'], 'y', 0.0, t) if 'translate' in tl else 0.0
            sx = _eval_scalar_curve(tl['scale'], 'x', 1.0, t) if 'scale' in tl else 1.0
            sy = _eval_scalar_curve(tl['scale'], 'y', 1.0, t) if 'scale' in tl else 1.0
            shx = _eval_scalar_curve(tl['shear'], 'x', 0.0, t) if 'shear' in tl else 0.0
            shy = _eval_scalar_curve(tl['shear'], 'y', 0.0, t) if 'shear' in tl else 0.0
            pose[bname] = (r, dx, dy, sx, sy, shx, shy)

        slots_tl = anim_data.get('slots', {})
        slot_rgba: dict[str, tuple[float, float, float, float]] = {}
        slot_att: dict[str, str | None] = {}
        for sname in self.setup_slots:
            def_col, def_att = self.slot_defaults[sname]
            stl = slots_tl.get(sname, {})
            slot_rgba[sname] = _eval_rgba_curve(stl['rgba'], def_col, t) if stl.get('rgba') else def_col
            if stl.get('attachment'):
                chosen = _eval_stepped(stl['attachment'], t)
                slot_att[sname] = def_att if chosen is None else chosen.get('name')
            else:
                slot_att[sname] = def_att

        do_key = _eval_stepped(anim_data.get('drawOrder', []), t)
        draw_order = decode_spine_draw_order(self.setup_slots, do_key.get('offsets') if do_key else None)

        anim_atts = anim_data.get('attachments', {})
        deform_streams: dict[str, np.ndarray] = {}
        if anim_atts:
            for sname in self.setup_slots:
                att_name = slot_att.get(sname)
                owner_skin, att, tl_skin, tl_att = self.resolve_attachment(skin, sname, att_name)
                if att is None or not tl_att:
                    continue
                d_keys = anim_atts.get(tl_skin, {}).get(sname, {}).get(tl_att, {}).get('deform')
                if not d_keys:
                    continue
                n_stream = self.stream_lens.get((tl_skin, sname, tl_att))
                if n_stream is None:
                    n_stream = _stream_len_for_sp_att(att)
                deform_streams[sname] = _eval_deform_timeline(d_keys, n_stream, t)

        return {
            't': t,
            'from_spjson': True,
            'pose': pose,
            'tint': (1.0, 1.0, 1.0, 1.0),
            'glow': {},
            'slot_rgba': slot_rgba,
            'slot_att': slot_att,
            'draw_order': draw_order,
            'deform_streams': deform_streams,
        }


def eval_spjson_pose(anim_or_sp: dict, t: float, anim_name: str | None = None, skin: str = 'default') -> dict:
    """Evaluate a Spine 4.2 `.spjson` pose (`bones`, `slots` rgba/attachment, `deform`, `drawOrder`)."""
    if anim_name is not None and 'animations' in anim_or_sp:
        return SpJsonEvaluator(anim_or_sp).eval_pose(anim_name, t, skin=skin)
    # Backward-compatible path when passed a single animation dict directly
    pose = {}
    for bname, tl in anim_or_sp.get('bones', {}).items():
        r = _eval_scalar_curve(tl['rotate'], 'value', 0.0, t) if 'rotate' in tl else 0.0
        dx = _eval_scalar_curve(tl['translate'], 'x', 0.0, t) if 'translate' in tl else 0.0
        dy = _eval_scalar_curve(tl['translate'], 'y', 0.0, t) if 'translate' in tl else 0.0
        sx = _eval_scalar_curve(tl['scale'], 'x', 1.0, t) if 'scale' in tl else 1.0
        sy = _eval_scalar_curve(tl['scale'], 'y', 1.0, t) if 'scale' in tl else 1.0
        shx = _eval_scalar_curve(tl['shear'], 'x', 0.0, t) if 'shear' in tl else 0.0
        shy = _eval_scalar_curve(tl['shear'], 'y', 0.0, t) if 'shear' in tl else 0.0
        pose[bname] = (r, dx, dy, sx, sy, shx, shy)
    return pose


def _resolve_mesh_entry(rig: dict, skin: str, slot_name: str, att_name: str) -> dict:
    if skin != 'default':
        extra = rig.get('extra_meshes', {}).get(skin, {})
        if att_name != slot_name and f'{slot_name}::{att_name}' in extra:
            return extra[f'{slot_name}::{att_name}']
        if slot_name in extra:
            return extra[slot_name]
    if att_name != slot_name and f'{slot_name}::{att_name}' in rig['mesh']:
        return rig['mesh'][f'{slot_name}::{att_name}']
    return rig['mesh'][slot_name]


def render_pose(
    rig: dict,
    sk: Skel,
    parts_im: dict[str, np.ndarray],
    frame: dict,
    *,
    skin: str = 'default',
    hang_h: float = 456.0,
    base_scale: float = 0.26,
    glow_alpha: float = 0.88,
    W: int = 440,
    H: int = 560,
    ox: int = 230,
    oy_branch: int = 96,
    disp_zoom: float = 0.85,
) -> np.ndarray:
    """Render Spine rig in Godot-exact coordinates with `drawOrder`, `slot_att`, `deform` & `rgba` glow."""
    px_per_spine = base_scale * disp_zoom
    oy_floor = int(round(oy_branch + hang_h * disp_zoom))

    canvas = np.zeros((H, W, 4), dtype=np.float32)
    canvas[..., 0] = 22.0
    canvas[..., 1] = 26.0
    canvas[..., 2] = 34.0
    canvas[..., 3] = 255.0

    for gx in range(0, W, 40):
        cv2.line(canvas, (gx, 0), (gx, H), (30, 35, 46, 255), 1)
    for gy in range(0, H, 40):
        cv2.line(canvas, (0, gy), (W, gy), (30, 35, 46, 255), 1)
    cv2.line(canvas, (ox, 32), (ox, H), (44, 52, 68, 255), 1)
    cv2.line(canvas, (0, oy_branch), (W, oy_branch), (146, 108, 66, 255), 2)
    cv2.line(canvas, (0, oy_floor), (W, oy_floor), (72, 186, 118, 255), 2)

    Wm = sk.world(frame['pose'])
    gt_raw = frame.get('tint', (1.0, 1.0, 1.0, 1.0))
    gt = gt_raw if len(gt_raw) == 4 else tuple(gt_raw) + (1.0,)
    glow_of = rig.get('glow_of', {})
    slot_by_name = {sl['name']: sl for sl in rig['slots']}
    ordered_names = frame.get('draw_order') or [sl['name'] for sl in rig['slots']]
    slot_att_map = frame.get('slot_att') or {}
    from_spjson = bool(frame.get('from_spjson', False))
    deform_verts_map = frame.get('deform') or {}
    deform_streams_map = frame.get('deform_streams') or {}

    for n in ordered_names:
        sl = slot_by_name[n]
        att_name = slot_att_map[n] if n in slot_att_map else sl.get('attachment')
        if not att_name:
            continue

        if from_spjson:
            col = frame['slot_rgba'].get(n, _parse_hex_rgba(sl.get('color', 'ffffffff')))
        else:
            if n in glow_of:
                ov = frame.get('slot_rgba', {}).get(n, (1.0, 1.0, 1.0, 1.0))
                ga = _clamp(glow_alpha * float(frame.get('glow', {}).get(n, 0.0)) * gt[3] * ov[3])
                col = (_clamp(ov[0]), _clamp(ov[1]), _clamp(ov[2]), ga)
            else:
                def_a = _parse_hex_rgba(sl.get('color', 'ffffffff'))[3]
                ov = frame.get('slot_rgba', {}).get(n, (1.0, 1.0, 1.0, def_a))
                col = (_clamp(gt[0] * ov[0]), _clamp(gt[1] * ov[1]), _clamp(gt[2] * ov[2]), _clamp(gt[3] * ov[3]))

        if col[3] <= 0.01:
            continue

        m = _resolve_mesh_entry(rig, skin, n, att_name)
        pk = m.get('part', att_name)
        im = parts_im[pk]
        ph, pw = im.shape[:2]
        uvs = np.array(m['uvs'], dtype=np.float32)
        src_xy = np.stack([uvs[:, 0] * pw, uvs[:, 1] * ph], axis=1)
        dst_world = deform_mesh(
            rig,
            sk,
            m,
            Wm,
            deform_verts=deform_verts_map.get(n),
            deform_stream=deform_streams_map.get(n),
        )
        dst_xy = np.stack([ox + dst_world[:, 0] * px_per_spine, oy_branch - dst_world[:, 1] * px_per_spine], axis=1)

        tris = m['tris']
        layer = np.zeros((H, W, 4), dtype=np.float32)
        for k in range(0, len(tris), 3):
            i0, i1, i2 = tris[k], tris[k + 1], tris[k + 2]
            t_src = np.float32([src_xy[i0], src_xy[i1], src_xy[i2]])
            t_dst = np.float32([dst_xy[i0], dst_xy[i1], dst_xy[i2]])
            x0 = max(0, int(np.floor(t_dst[:, 0].min())))
            y0 = max(0, int(np.floor(t_dst[:, 1].min())))
            x1 = min(W, int(np.ceil(t_dst[:, 0].max())) + 1)
            y1 = min(H, int(np.ceil(t_dst[:, 1].max())) + 1)
            if x1 <= x0 or y1 <= y0:
                continue
            sx0 = max(0, int(np.floor(t_src[:, 0].min())) - 1)
            sy0 = max(0, int(np.floor(t_src[:, 1].min())) - 1)
            sx1 = min(pw, int(np.ceil(t_src[:, 0].max())) + 2)
            sy1 = min(ph, int(np.ceil(t_src[:, 1].max())) + 2)
            if sx1 <= sx0 or sy1 <= sy0:
                continue
            r_src = t_src - np.float32([sx0, sy0])
            r_dst = t_dst - np.float32([x0, y0])
            patch = im[sy0:sy1, sx0:sx1]
            M = cv2.getAffineTransform(r_src, r_dst)
            warped = cv2.warpAffine(patch, M, (x1 - x0, y1 - y0), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
            mask = np.zeros((y1 - y0, x1 - x0), dtype=np.uint8)
            cv2.fillConvexPoly(mask, np.int32(np.round(r_dst)), 255)
            m_on = mask > 0
            sub = layer[y0:y1, x0:x1]
            sub[m_on] = np.maximum(sub[m_on], warped[m_on].astype(np.float32))

        a = (layer[..., 3:4] / 255.0) * col[3]
        rgb = layer[..., :3] * np.array(col[:3], dtype=np.float32)
        if sl.get('blend') == 'additive':
            canvas[..., :3] = np.clip(canvas[..., :3] + rgb * a, 0.0, 255.0)
        else:
            canvas[..., :3] = canvas[..., :3] * (1.0 - a) + rgb * a

    return np.clip(canvas[..., :3], 0, 255).astype(np.uint8)


def _triangle_areas(pts: np.ndarray, tris_arr: np.ndarray) -> np.ndarray:
    p0 = pts[tris_arr[:, 0]]
    p1 = pts[tris_arr[:, 1]]
    p2 = pts[tris_arr[:, 2]]
    return (p1[:, 0] - p0[:, 0]) * (p2[:, 1] - p0[:, 1]) - (p2[:, 0] - p0[:, 0]) * (p1[:, 1] - p0[:, 1])


def _max_pose_rest_err(pose_d: dict) -> float:
    err = 0.0
    for v in pose_d.values():
        shx = v[5] if len(v) > 5 else 0.0
        shy = v[6] if len(v) > 6 else 0.0
        e = max(abs(v[0]), abs(v[1]), abs(v[2]), abs(v[3] - 1.0), abs(v[4] - 1.0), abs(shx), abs(shy))
        if e > err:
            err = float(e)
    return err


def _stream_to_vertex_deltas(wts: list[list[tuple[str, float]]], stream: np.ndarray | None) -> np.ndarray | None:
    if stream is None:
        return None
    out = np.zeros((len(wts), 2), dtype=np.float64)
    idx = 0
    for vi, wl in enumerate(wts):
        out[vi, 0] = stream[idx]
        out[vi, 1] = stream[idx + 1]
        idx += 2 * len(wl)
    return out


def audit_monster(name: str, cfg: dict) -> tuple[dict, Skel, dict, dict, dict, SpJsonEvaluator, list[str]]:
    errors: list[str] = []
    rig = json.loads((OUT_ROOT / name / 'rig_static.json').read_text('utf-8'))
    sk = Skel(rig['bones'], tuple(rig['origin']))
    with open(OUT_ROOT / name / 'frames.pkl', 'rb') as fh:
        allframes = pickle.load(fh)

    # 1) Packaged files, atlas parity & .tscn compliance checks
    ad = ANIM_DEST / name
    spjson_path = ad / f'{name}.spjson'
    atlas_path = ad / f'{name}.atlas'
    spatlas_path = ad / f'{name}.spatlas'
    png_path = ad / f'{name}.png'
    tres_path = ad / f'{name}_skel_data.tres'
    for p in (spjson_path, atlas_path, spatlas_path, png_path, tres_path):
        if not p.is_file():
            errors.append(f'{name}: missing packaged file {p}')

    sp = json.loads(spjson_path.read_text('utf-8'))
    atlas_text = atlas_path.read_text('utf-8')
    spatlas = json.loads(spatlas_path.read_text('utf-8'))
    if sp.get('skeleton', {}).get('spine') != '4.2.0':
        errors.append(f'{name}: spine version != 4.2.0')
    if spatlas.get('atlas_data') != atlas_text:
        errors.append(f'{name}: .spatlas atlas_data != .atlas')
    regions = set(re.findall(r'^([^\s:\r\n][^:\r\n]*)\r?\n  rotate:', atlas_text, re.MULTILINE))
    sp_skins_by_name = {s['name']: s.get('attachments', {}) for s in sp.get('skins', [])}
    for req_skin in cfg['skins']:
        if req_skin not in sp_skins_by_name:
            errors.append(f'{name}: missing required skin {req_skin!r} in .spjson')
    for skin_obj in sp.get('skins', []):
        for _sname, slot_atts in skin_obj.get('attachments', {}).items():
            for aname, att in slot_atts.items():
                if aname not in regions:
                    errors.append(f'{name}: attachment key {aname} missing from atlas regions')
                path_k = att.get('path', aname)
                if path_k not in regions:
                    errors.append(f'{name}: attachment path {path_k} missing from atlas regions')

    for anim_name in REQUIRED_ANIMS + tuple(cfg.get('extra_anims', ())):
        if anim_name not in sp.get('animations', {}) or not sp['animations'][anim_name].get('bones'):
            errors.append(f'{name}: missing/empty animation {anim_name}')

    for atk_name, (exp_dur, exp_events) in cfg.get('attack_specs', {}).items():
        if atk_name not in sp.get('animations', {}):
            errors.append(f'{name}: missing attack clip {atk_name}')
            continue
        actual_evs = [(ev.get('name'), round(float(ev.get('time', -1.0)), 3)) for ev in sp['animations'][atk_name].get('events', [])]
        if actual_evs != exp_events:
            errors.append(f'{name}/{atk_name}: events mismatch got={actual_evs}, expected={exp_events}')
        if atk_name in allframes:
            got_dur = round(float(allframes[atk_name][-1]['t']), 3)
            if abs(got_dur - exp_dur) > 0.002:
                errors.append(f'{name}/{atk_name}: duration mismatch got={got_dur}, expected={exp_dur}')

    scene_text = (SCENES_DEST / f'{name}.tscn').read_text('utf-8')
    for bad in ('Sprite2D', 'Polygon2D', 'Skeleton2D', 'Bone2D'):
        if f'type="{bad}"' in scene_text:
            errors.append(f'{name}.tscn: forbidden node type {bad}')
    if re.search(r'^z_(?:index|as_relative)\s*=', scene_text, re.MULTILINE):
        errors.append(f'{name}.tscn: forbidden z_index/z_as_relative override')
    for req_node in ('Visuals', 'Bounds', 'CenterPos', 'IntentPos', 'OrbPos', 'TalkPos'):
        if f'[node name="{req_node}"' not in scene_text:
            errors.append(f'{name}.tscn: missing node {req_node}')
    if 'res://STS2_Things/Visuals/NHangingCreatureVisuals.cs' not in scene_text:
        errors.append(f'{name}.tscn: missing NHangingCreatureVisuals.cs script')

    # 2) Precompute vectorized PreparedMesh tables (for both default & extra skins, plus spjson parity!)
    ev = SpJsonEvaluator(sp)
    bone_names = [b['name'] for b in sp['bones']]
    slot_bone_map = {sl['name']: sl['bone'] for sl in sp['slots']}
    setup_slots = [sl['name'] for sl in sp['slots']]
    glow_set = set(rig.get('glow_of', {}).keys())
    W_rest = sk.world({})
    W_rest_stack = _world_stack(sk, W_rest)

    prep_meshes: dict[tuple[str, str], PreparedMesh] = {}
    tris_cache: dict[tuple[str, str], np.ndarray] = {}
    rest_areas: dict[tuple[str, str], np.ndarray] = {}
    for skin_name in cfg['skins']:
        for sname in setup_slots:
            if sname in glow_set:
                continue
            m = _resolve_mesh_entry(rig, skin_name, sname, sname)
            pm = PreparedMesh(rig, sk, mesh_entry=m)
            tris_arr = np.asarray(m['tris'], dtype=np.int32).reshape(-1, 3)
            prep_meshes[(skin_name, sname)] = pm
            tris_cache[(skin_name, sname)] = tris_arr
            rpts = pm.evaluate(W_rest_stack)
            rest_areas[(skin_name, sname)] = _triangle_areas(rpts, tris_arr)

            # Verify direct `.spjson` vertex decoding matches `rig_static.json` at rest!
            _own_sk, sp_att, _tl_sk, _tl_att = ev.resolve_attachment(skin_name, sname, sname)
            if sp_att is None:
                errors.append(f'{name}: missing spjson attachment for ({skin_name}, {sname})')
            else:
                pm_sp = PreparedMesh(rig, sk, sp_att=sp_att, slot_bone=slot_bone_map[sname], bone_names=bone_names)
                rpts_sp = pm_sp.evaluate(W_rest_stack)
                rest_diff = float(np.max(np.abs(rpts - rpts_sp)))
                if rest_diff > 0.15:
                    errors.append(f'{name}: spjson vs rig_static rest mesh diff={rest_diff:.4f} on ({skin_name}, {sname})')

    # Verify weighted vs unweighted deform_mesh path self-consistency on single-bone attachment
    for sname in setup_slots:
        if sname in glow_set:
            continue
        m = rig['mesh'][sname]
        if all(len(wl) == 1 and wl[0][0] == slot_bone_map[sname] for wl in m['wts']):
            # Synthetic unweighted test matching this mesh
            synth_verts = []
            ox0, oy0 = rig['origin']
            bx, by = sk.setup[slot_bone_map[sname]]
            for px, py in m['world']:
                synth_verts.extend([px - ox0 - bx, oy0 - py - by])
            synth_att = {'uvs': [round(float(v), 5) for pair in m['uvs'] for v in pair], 'vertices': synth_verts}
            rng = np.random.default_rng(7)
            d_test = rng.normal(0.0, 2.0, size=(len(m['world']), 2))
            p_w = deform_mesh(rig, sk, m, W_rest, deform_verts=d_test)
            p_u = deform_mesh(rig, sk, m, W_rest, deform_stream=d_test.reshape(-1), sp_att=synth_att, slot_bone=slot_bone_map[sname])
            if float(np.max(np.abs(p_w - p_u))) > 1e-3:
                errors.append(f'{name}: weighted vs unweighted deform_mesh mismatch on {sname}')
            break

    # 3) Exhaustive 60Hz sim + spjson validation
    neg_scales = 0
    min_scale = 999.0
    inversions = 0
    inv_samples: list[str] = []
    draw_order_errs = 0
    slot_att_errs = 0
    rgba_errs = 0
    deform_key_err = 0.0
    moss_deform_err = 0.0
    die_final_min_y_sim = 99999.0
    die_final_min_y_sp = 99999.0
    loop_pos_err = 0.0
    loop_rot_err = 0.0
    loop_deform_err = 0.0
    rest_boundary_err = 0.0
    tip_pin_drift_sim = 0.0
    tip_pin_drift_sp = 0.0
    max_attack_root_rot: dict[str, float] = {}

    root_bone = cfg['root_bone']
    tip_bone = cfg['tip_bone']
    tip_rest_pos = W_rest[tip_bone][:2, 2]
    hanging_clips = set(cfg['hanging_clips'])
    rest_both_clips = set(cfg['rest_both_clips'])
    rest_start_clips = set(cfg['rest_start_clips'])
    rest_end_clips = set(cfg['rest_end_clips'])
    glow_of = rig.get('glow_of', {})
    glow_alpha = float(cfg['glow_alpha'])

    for cname, frames in allframes.items():
        anim_sp = sp['animations'][cname]
        is_atk = cname in cfg.get('attack_specs', {})
        if is_atk:
            max_attack_root_rot[cname] = 0.0

        # Validate every drawOrder key in .spjson is structurally valid
        for dk in anim_sp.get('drawOrder', []):
            try:
                decode_spine_draw_order(setup_slots, dk.get('offsets'))
            except ValueError as exc:
                draw_order_errs += 1
                errors.append(f'{name}/{cname}: invalid spjson drawOrder key {dk}: {exc}')

        n_f = len(frames)
        for fi, fr in enumerate(frames):
            t = float(fr['t'])
            sp_fr_def = ev.eval_pose(cname, t, skin='default')

            # Compare sim vs spjson drawOrder, slot_att, rgba
            sim_do = fr.get('draw_order') or setup_slots
            if sp_fr_def['draw_order'] != sim_do:
                draw_order_errs += 1
                if draw_order_errs <= 5:
                    errors.append(f'{name}/{cname}@{t:.4f}s: drawOrder spjson != sim')

            gt_raw = fr.get('tint', (1.0, 1.0, 1.0, 1.0))
            gt = gt_raw if len(gt_raw) == 4 else tuple(gt_raw) + (1.0,)
            sim_att_map = fr.get('slot_att') or {}
            for sname in setup_slots:
                sim_att = sim_att_map.get(sname, ev.slot_defaults[sname][1])
                if sp_fr_def['slot_att'][sname] != sim_att:
                    slot_att_errs += 1
                if sname in glow_of:
                    ov = fr.get('slot_rgba', {}).get(sname, (1.0, 1.0, 1.0, 1.0))
                    sim_col = (_clamp(ov[0]), _clamp(ov[1]), _clamp(ov[2]),
                               _clamp(glow_alpha * float(fr.get('glow', {}).get(sname, 0.0)) * gt[3] * ov[3]))
                else:
                    def_a = ev.slot_defaults[sname][0][3]
                    ov = fr.get('slot_rgba', {}).get(sname, (1.0, 1.0, 1.0, def_a))
                    sim_col = (_clamp(gt[0] * ov[0]), _clamp(gt[1] * ov[1]), _clamp(gt[2] * ov[2]), _clamp(gt[3] * ov[3]))
                if max(abs(a - b) for a, b in zip(sim_col, sp_fr_def['slot_rgba'][sname])) > 0.025:
                    rgba_errs += 1

            # Check deform keyframe parity (sim vs spjson) on all exported deform sample indices (every 2nd + last)
            is_deform_key = (fi % 2 == 0 or fi == n_f - 1)
            if is_deform_key:
                for sname in setup_slots:
                    if sname in glow_set:
                        continue
                    d_sim = fr.get('deform', {}).get(sname)
                    ds_sp = sp_fr_def['deform_streams'].get(sname)
                    if d_sim is None and ds_sp is None:
                        continue
                    m = rig['mesh'][sname]
                    a_sim = np.zeros((len(m['wts']), 2), dtype=np.float64) if d_sim is None else np.asarray(d_sim, dtype=np.float64)
                    a_sp = _stream_to_vertex_deltas(m['wts'], ds_sp)
                    if a_sp is None:
                        a_sp = np.zeros_like(a_sim)
                    deform_key_err = max(deform_key_err, float(np.max(np.abs(a_sim - a_sp))))

            # Evaluate BOTH sim and spjson (for all skins in cfg['skins'])
            eval_targets = [('sim', 'default', fr), ('spjson', 'default', sp_fr_def)]
            for extra_sk in cfg['skins']:
                if extra_sk != 'default':
                    eval_targets.append(('spjson', extra_sk, ev.eval_pose(cname, t, skin=extra_sk)))

            for tag, skin_name, f_eval in eval_targets:
                pose_d = f_eval['pose']
                if skin_name == 'default':
                    for v in pose_d.values():
                        sx, sy = float(v[3]), float(v[4])
                        min_scale = min(min_scale, sx, sy)
                        if sx <= 0.0 or sy <= 0.0:
                            neg_scales += 1
                    if is_atk and root_bone in pose_d:
                        max_attack_root_rot[cname] = max(max_attack_root_rot[cname], abs(float(pose_d[root_bone][0])))

                Wm = sk.world(pose_d)
                W_stack = _world_stack(sk, Wm)

                if cname in hanging_clips and skin_name == 'default':
                    drift = float(np.linalg.norm(Wm[tip_bone][:2, 2] - tip_rest_pos))
                    if tag == 'sim':
                        tip_pin_drift_sim = max(tip_pin_drift_sim, drift)
                    else:
                        tip_pin_drift_sp = max(tip_pin_drift_sp, drift)

                # Rest-pose boundary checks
                check_rest = (
                    (cname in rest_both_clips and (fi == 0 or fi == n_f - 1))
                    or (cname in rest_start_clips and fi == 0)
                    or (cname in rest_end_clips and fi == n_f - 1)
                )
                if check_rest and skin_name == 'default':
                    berr = _max_pose_rest_err(pose_d)
                    rest_boundary_err = max(rest_boundary_err, berr)
                    if f_eval.get('deform'):
                        for darr in f_eval['deform'].values():
                            rest_boundary_err = max(rest_boundary_err, float(np.max(np.abs(darr))))
                    elif f_eval.get('deform_streams'):
                        for sarr in f_eval['deform_streams'].values():
                            rest_boundary_err = max(rest_boundary_err, float(np.max(np.abs(sarr))))

                # Deformed mesh triangle inversion & die floor calibration check
                for sname in setup_slots:
                    if sname in glow_set:
                        continue
                    if tag == 'spjson':
                        if not f_eval['slot_att'].get(sname):
                            continue
                        if f_eval['slot_rgba'].get(sname, (1, 1, 1, 1))[3] <= 0.01:
                            continue
                    else:
                        sim_att = (fr.get('slot_att') or {}).get(sname, ev.slot_defaults[sname][1])
                        if not sim_att:
                            continue

                    pm = prep_meshes[(skin_name, sname)]
                    pts = pm.evaluate(
                        W_stack,
                        deform_verts=f_eval.get('deform', {}).get(sname) if tag == 'sim' else None,
                        deform_stream=f_eval.get('deform_streams', {}).get(sname) if tag == 'spjson' else None,
                    )
                    if tag == 'spjson' and skin_name != 'default' and is_deform_key:
                        # Ensure extra skin inherits/matches default deform geometry!
                        pts_def = prep_meshes[('default', sname)].evaluate(
                            W_stack,
                            deform_stream=sp_fr_def['deform_streams'].get(sname),
                        )
                        moss_deform_err = max(moss_deform_err, float(np.max(np.abs(pts - pts_def))))

                    areas = _triangle_areas(pts, tris_cache[(skin_name, sname)])
                    r_areas = rest_areas[(skin_name, sname)]
                    bad = np.where((r_areas * areas) < -1e-2)[0]
                    if len(bad) > 0:
                        inversions += int(len(bad))
                        for ti in bad[:3]:
                            if len(inv_samples) < 12:
                                inv_samples.append(f'{name}/{cname}[{tag}:{skin_name}]@{t:.2f}s:{sname}[tri={int(ti)}]')

                    if cname == 'die' and fi == n_f - 1 and skin_name == 'default':
                        if tag == 'sim':
                            die_final_min_y_sim = min(die_final_min_y_sim, float(pts[:, 1].min()))
                        else:
                            die_final_min_y_sp = min(die_final_min_y_sp, float(pts[:, 1].min()))

        if cname == 'idle_loop':
            f_sp0 = ev.eval_pose('idle_loop', 0.0, skin='default')
            f_sp1 = ev.eval_pose('idle_loop', frames[-1]['t'], skin='default')
            W0 = sk.world(f_sp0['pose'])
            W1 = sk.world(f_sp1['pose'])
            for b in sk.idx:
                loop_pos_err = max(loop_pos_err, float(np.linalg.norm(W0[b][:, 2] - W1[b][:, 2])))
                loop_rot_err = max(loop_rot_err, float(np.linalg.norm(W0[b][:2, :2] - W1[b][:2, :2])))
            for sname in setup_slots:
                d0 = f_sp0['deform_streams'].get(sname)
                d1 = f_sp1['deform_streams'].get(sname)
                if d0 is not None or d1 is not None:
                    a0 = np.zeros_like(d1) if d0 is None else d0
                    a1 = np.zeros_like(d0) if d1 is None else d1
                    loop_deform_err = max(loop_deform_err, float(np.max(np.abs(a0 - a1))))

    target_floor_y = -cfg['hang_h'] / cfg['scale']
    floor_err_sim_px = abs(die_final_min_y_sim - target_floor_y) * cfg['scale']
    floor_err_sp_px = abs(die_final_min_y_sp - target_floor_y) * cfg['scale']
    floor_err_px = max(floor_err_sim_px, floor_err_sp_px)

    if neg_scales > 0:
        errors.append(f'{name}: {neg_scales} negative scales')
    if min_scale <= 0.08:
        errors.append(f'{name}: min_scale={min_scale:.4f} <= 0.08')
    if inversions > 0:
        errors.append(f'{name}: {inversions} deformed mesh inversions: {inv_samples}')
    if draw_order_errs > 0:
        errors.append(f'{name}: {draw_order_errs} drawOrder errors/mismatches')
    if slot_att_errs > 0:
        errors.append(f'{name}: {slot_att_errs} slot_att mismatches')
    if rgba_errs > 0:
        errors.append(f'{name}: {rgba_errs} slot_rgba mismatches')
    if deform_key_err > 0.08:
        errors.append(f'{name}: spjson vs sim deform keyframe err={deform_key_err:.4f} > 0.08')
    if moss_deform_err > 0.08:
        errors.append(f'{name}: extra skin vs default deform err={moss_deform_err:.4f} > 0.08')
    if loop_pos_err > 0.25 or loop_rot_err > 0.002 or loop_deform_err > 0.05:
        errors.append(
            f'{name}: idle_loop drift pos={loop_pos_err:.4f}, rot={loop_rot_err:.5f}, deform={loop_deform_err:.4f}'
        )
    tip_drift_sp_px = tip_pin_drift_sp * cfg['scale']
    if tip_pin_drift_sim > 0.05 or tip_drift_sp_px > 0.50:
        errors.append(
            f'{name}: {tip_bone} pinning drift sim={tip_pin_drift_sim:.4f}, '
            f'sp={tip_pin_drift_sp:.4f} ({tip_drift_sp_px:.3f}px) in hanging clips'
        )
    if floor_err_px > 4.0:
        errors.append(
            f'{name}: die floor error {floor_err_px:.2f}px > 4.0px '
            f'(sim={die_final_min_y_sim:.1f}, sp={die_final_min_y_sp:.1f}, target={target_floor_y:.1f})'
        )
    for atk_name, max_r in max_attack_root_rot.items():
        if max_r > 18.0:
            errors.append(f'{name}/{atk_name}: root bone {root_bone} rotation {max_r:.2f}deg exceeds 18deg budget!')
    if rest_boundary_err > 0.06:
        errors.append(f'{name}: rest-pose boundary discontinuity err={rest_boundary_err:.4f}')

    meta = json.loads((PARTS_ROOT / name / 'meta.json').read_text('utf-8'))
    parts_im = {pk: np.array(Image.open(PARTS_ROOT / name / f'{pk}.png').convert('RGBA')) for pk in meta}

    rot_str = ', '.join(f'{k}:{v:.1f}deg' for k, v in max_attack_root_rot.items())
    extra_skin_str = f', moss_def_err={moss_deform_err:.4f}' if len(cfg['skins']) > 1 else ''
    print(
        f'[audit] {name:15s}: atlas={rig["page"][0]}x{rig["page"][1]}, bones={len(sp["bones"]):2d}, '
        f'slots={len(sp["slots"]):2d}, skins={[s["name"] for s in sp["skins"]]}, anims={len(sp["animations"])}, '
        f'inv={inversions}, neg_sc={neg_scales}, min_sc={min_scale:.3f}, '
        f'do_err={draw_order_errs}, att_err={slot_att_errs}, def_err={deform_key_err:.4f}{extra_skin_str}, '
        f'loop=(pos:{loop_pos_err:.4f},rot:{loop_rot_err:.5f},def:{loop_deform_err:.4f}), '
        f'rest_err={rest_boundary_err:.4f}, tip_drift=(sim:{tip_pin_drift_sim:.4f},sp:{tip_pin_drift_sp:.4f},{tip_drift_sp_px:.2f}px), '
        f'atk_root=[{rot_str}], '
        f'die_y=(sim:{die_final_min_y_sim:.1f},sp:{die_final_min_y_sp:.1f},tgt:{target_floor_y:.1f},err:{floor_err_px:.2f}px)'
    )
    return rig, sk, parts_im, allframes, sp, ev, errors


def main() -> None:
    all_errors: list[str] = []
    loaded = {}
    for name, cfg in MONSTER_CFG.items():
        rig, sk, parts_im, allframes, sp, ev, errs = audit_monster(name, cfg)
        loaded[name] = (rig, sk, parts_im, allframes, sp, ev, cfg)
        all_errors.extend(errs)

    # Expanded 4-row x 9-column high-resolution pose audit contact sheet rendered directly from `.spjson`
    # (verifying deform, drawOrder, slot_att, rgba glow & `moss` skin across every beat + floor drop!).
    picks = [
        # Row 0: hanging_worm (idle, attack coil/spit1/spit2, cast curl, power_up moss curl, hurt, die fall & floor)
        ('hanging_worm', 'default', 'idle_loop', 0.80,  'Worm: idle 0.80s S-Wave Hang'),
        ('hanging_worm', 'default', 'attack',    0.22,  'Worm: atk 0.22s Coil Windup'),
        ('hanging_worm', 'default', 'attack',    0.36,  'Worm: atk 0.36s SPIT 1'),
        ('hanging_worm', 'moss',    'attack',    0.52,  'Worm [MOSS]: atk 0.52s SPIT 2'),
        ('hanging_worm', 'default', 'cast',      0.68,  'Worm: cast 0.68s Pillbug Curl'),
        ('hanging_worm', 'moss',    'power_up',  0.70,  'Worm [MOSS]: pwr 0.70s Curl'),
        ('hanging_worm', 'default', 'hurt',      0.09,  'Worm: hurt 0.09s Whip Wince'),
        ('hanging_worm', 'default', 'die',       0.40,  'Worm: die 0.40s Tumble Drop'),
        ('hanging_worm', 'default', 'die',       1.45,  'Worm: die 1.45s Floor Corpse'),

        # Row 1: hanging_cocoon (idle heartbeat, attack haul/catapult/recoil, cast harden, power_up, hurt, die fall & floor)
        ('hanging_cocoon', 'default', 'idle_loop', 0.425, 'Cocoon: idle 0.43s Heartbeat'),
        ('hanging_cocoon', 'default', 'attack',    0.23,  'Cocoon: atk 0.23s Haul Back'),
        ('hanging_cocoon', 'default', 'attack',    0.38,  'Cocoon: atk 0.38s CATAPULT'),
        ('hanging_cocoon', 'default', 'attack',    0.62,  'Cocoon: atk 0.62s Pendulum'),
        ('hanging_cocoon', 'default', 'cast',      0.68,  'Cocoon: cast 0.68s Armored'),
        ('hanging_cocoon', 'default', 'power_up',  0.78,  'Cocoon: pwr 0.78s Armor Pulse'),
        ('hanging_cocoon', 'default', 'hurt',      0.09,  'Cocoon: hurt 0.09s Knock'),
        ('hanging_cocoon', 'default', 'die',       0.42,  'Cocoon: die 0.42s Tumble Drop'),
        ('hanging_cocoon', 'default', 'die',       1.45,  'Cocoon: die 1.45s Split Husk'),

        # Row 2: bloodwing_moth (idle, blink, attack windup/quill1/quill2, cast cloak, power_up burst, hurt, summon)
        ('bloodwing_moth', 'default', 'idle_loop', 0.85,  'Moth: idle 0.85s Hover Sway'),
        ('bloodwing_moth', 'default', 'attack',    0.22,  'Moth: atk 0.22s Wide Rear-Up'),
        ('bloodwing_moth', 'default', 'attack',    0.31,  'Moth: atk 0.31s QUILL 1'),
        ('bloodwing_moth', 'default', 'attack',    0.51,  'Moth: atk 0.51s QUILL 2'),
        ('bloodwing_moth', 'default', 'attack',    0.71,  'Moth: atk 0.71s QUILL 3'),
        ('bloodwing_moth', 'default', 'cast',      0.68,  'Moth: cast 0.68s Bat Cloak'),
        ('bloodwing_moth', 'default', 'power_up',  0.94,  'Moth: pwr 0.94s Burst Flare'),
        ('bloodwing_moth', 'default', 'hurt',      0.09,  'Moth: hurt 0.09s Flare Wince'),
        ('bloodwing_moth', 'default', 'summon',    0.18,  'Moth: summon 0.18s Drop'),

        # Row 3: bloodwing_moth (`attack_razor` windup/cleave/follow/brake + `die` drop & floor)
        ('bloodwing_moth', 'default', 'attack_razor', 0.22, 'Moth: razor 0.22s Draw Scythe'),
        ('bloodwing_moth', 'default', 'attack_razor', 0.33, 'Moth: razor 0.33s SLASH WAVE'),
        ('bloodwing_moth', 'default', 'attack_razor', 0.40, 'Moth: razor 0.40s Cleave Peak'),
        ('bloodwing_moth', 'default', 'attack_razor', 0.48, 'Moth: razor 0.48s SLASH HIT'),
        ('bloodwing_moth', 'default', 'attack_razor', 0.56, 'Moth: razor 0.56s Follow Thru'),
        ('bloodwing_moth', 'default', 'attack_razor', 0.68, 'Moth: razor 0.68s Brake Flare'),
        ('bloodwing_moth', 'default', 'attack_razor', 0.94, 'Moth: razor 0.94s Return Idle'),
        ('bloodwing_moth', 'default', 'die',          0.42, 'Moth: die 0.42s Tumble Drop'),
        ('bloodwing_moth', 'default', 'die',          1.45, 'Moth: die 1.45s Floor Corpse'),
    ]

    CW, CH = 440, 560
    COLS, ROWS = 9, 4
    font_title = ImageFont.load_default(size=19)
    font_tag = ImageFont.load_default(size=14)
    sheet = Image.new('RGB', (CW * COLS, CH * ROWS), (14, 16, 22))

    for idx, (mname, skin, clip, t_pick, label) in enumerate(picks):
        rig, sk, parts_im, _allframes, _sp, ev, cfg = loaded[mname]
        fr_sp = ev.eval_pose(clip, t_pick, skin=skin)
        img_arr = render_pose(
            rig, sk, parts_im, fr_sp,
            skin=skin,
            hang_h=cfg['hang_h'],
            base_scale=cfg['scale'],
            glow_alpha=cfg['glow_alpha'],
            W=CW, H=CH,
            ox=230, oy_branch=96, disp_zoom=0.85,
        )
        tile = Image.fromarray(img_arr)
        d = ImageDraw.Draw(tile)
        d.rectangle([0, 0, CW, 34], fill=(12, 15, 22))
        if skin == 'moss':
            col_txt = (156, 240, 174)
        elif clip == 'die':
            col_txt = (255, 174, 150)
        elif '(DO)' in label or 'SLASH' in label:
            col_txt = (146, 226, 255)
        else:
            col_txt = (252, 228, 148)
        d.text((8, 6), label, fill=col_txt, font=font_title)

        oy_fl = int(round(96 + cfg['hang_h'] * 0.85))
        d.text((6, 75), 'BRANCH (y=0)', fill=(208, 162, 110), font=font_tag)
        d.text((6, oy_fl - 19), 'FLOOR (Godot y=0)', fill=(116, 224, 156), font=font_tag)
        d.rectangle([0, 0, CW - 1, CH - 1], outline=(38, 44, 58), width=1)
        sheet.paste(tile, ((idx % COLS) * CW, (idx // COLS) * CH))

    sheet.save(AUDIT_JPG, quality=92)
    print(f'Saved visual pose audit sheet ({CW * COLS}x{CH * ROWS}) -> {AUDIT_JPG}')

    if all_errors:
        print('AUDIT ERRORS DETECTED:')
        for e in all_errors:
            print(f'  - {e}')
        raise SystemExit(1)
    print('ALL 60Hz RIG, DEFORM, DRAWORDER, MULTI-SKIN, INVERSION, PINNING, FLOOR-DROP & SCENE AUDIT CHECKS PASSED!')


if __name__ == '__main__':
    main()
