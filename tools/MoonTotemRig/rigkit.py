"""Spine 4.2 Rig Builder & Per-Slot RGBA Exporter for ThingsMoonTotem V2 (月之图腾).

Reuses shared CaveMawRig/rigkit.py for atlas packing and mesh generation, while supporting:
  - Both GLOW_OF additive overlays (`eye_lunar_glow`) and standalone ADDITIVE_SLOTS (`moon_orb_glow` behind `moon_orb`).
  - Per-slot RGBA timelines for `lunar_wave`, `ice_shards_l`, `ice_shards_r`, `moon_orb`, and tier accents.
  - Clean slot state resets & tight visible-body skeleton bounds.
"""
import importlib
import importlib.util
import json
import math
import pickle
import sys
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent
SHARED = HERE.parent / 'CaveMawRig'
sys.path.insert(0, str(SHARED))
sys.path.insert(0, str(HERE))

_spec = importlib.util.spec_from_file_location('_shared_rigkit', str(SHARED / 'rigkit.py'))
_rk = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(_rk)
from rigutil import Pose, clamp  # noqa: E402

R = _rk.R
NAME = _rk.NAME
GLOW_OF = _rk.GLOW_OF
ADDITIVE_SLOTS = tuple(getattr(R, 'ADDITIVE_SLOTS', tuple(GLOW_OF.keys())))
CHAINS = _rk.CHAINS
FPS = _rk.FPS


def simulate_totem(sk, A, name, dur, loop, init=None):
    n = int(math.ceil(dur * FPS - 1e-9))
    sub = 4
    dt = 1.0 / (FPS * sub)
    warm = 2 if loop else 0
    total = (warm + 1) * n * sub if loop else n * sub
    cb = [b for c in CHAINS.values() for b in c['bones']]
    state = {b: (list(init[b]) if init and b in init else [0.0, 0.0]) for b in cb}
    out = []
    post = getattr(R, 'post', None)
    for k in range(total + 1):
        tt = (k * dt) % dur if loop else min(k * dt, dur)
        f = A.FUNCS[name](tt)
        P = Pose(f.P)
        if k % sub == 0 and (not loop or k >= warm * n * sub):
            if post:
                post(P, sk.world(P), f, sk)
            t_out = tt if not loop else (k - warm * n * sub) * dt
            slot_rgba = {s: tuple(c) for s, c in f.extra.get('slot_rgba', {}).items()}
            out.append({
                't': round(t_out, 5),
                'pose': dict(P),
                'feet': f.extra.get('feet', {}),
                'glow': {g: clamp(f.glow.get(g, 0.0)) for g in ADDITIVE_SLOTS},
                'tint': tuple(f.tint),
                'slot_rgba': slot_rgba,
            })
    out = out[:n + 1]
    if loop:
        out[-1] = dict(out[0], t=round(dur, 5))
    return out, {b: tuple(state[b]) for b in state}


def build_anim_totem(sk, rig, frames, glow_alpha):
    times = [f['t'] for f in frames]
    bones = {}
    for b in sk.idx:
        rot = [(f['pose'].get(b, (0, 0, 0, 1, 1))[0],) for f in frames]
        tr = [tuple(f['pose'].get(b, (0, 0, 0, 1, 1))[1:3]) for f in frames]
        sc = [tuple(f['pose'].get(b, (0, 0, 0, 1, 1))[3:5]) for f in frames]
        tl = {}
        if any(abs(v[0]) > 1e-3 for v in rot):
            ks = _rk.reduce_keys(times, rot, (0.05,))
            tl['rotate'] = [{'time': round(times[k], 4), 'value': round(rot[k][0], 3)} for k in ks]
        if any(abs(v[0]) > 1e-3 or abs(v[1]) > 1e-3 for v in tr):
            ks = _rk.reduce_keys(times, tr, (0.06, 0.06))
            tl['translate'] = [{'time': round(times[k], 4), 'x': round(tr[k][0], 2), 'y': round(tr[k][1], 2)} for k in ks]
        if any(abs(v[0] - 1) > 1e-4 or abs(v[1] - 1) > 1e-4 for v in sc):
            ks = _rk.reduce_keys(times, sc, (0.0006, 0.0006))
            tl['scale'] = [{'time': round(times[k], 4), 'x': round(sc[k][0], 4), 'y': round(sc[k][1], 4)} for k in ks]
        if tl:
            for arr in tl.values():
                if arr[0]['time'] == 0:
                    del arr[0]['time']
            bones[b] = tl

    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
    additive_set = set(ADDITIVE_SLOTS)
    slots = {}

    for g in ADDITIVE_SLOTS:
        vals = []
        for f in frames:
            gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
            ov = f['slot_rgba'].get(g, (1.0, 1.0, 1.0, 1.0))
            a = clamp(glow_alpha * f['glow'].get(g, 0.0) * gt[3] * ov[3])
            vals.append((clamp(ov[0]), clamp(ov[1]), clamp(ov[2]), a))
        ks = _rk.reduce_keys(times, vals, (0.005,) * 4)
        slots[g] = {'rgba': [{'time': round(times[k], 4), 'color': _rk.hexcol(*vals[k])} for k in ks]}

    always_key_slots = hidden_at_rest | {'moon_orb', 'wing_left', 'wing_right', 'horned_mask'}
    for s in rig['slots']:
        sname = s['name']
        if sname in additive_set:
            continue
        default_a = 0.0 if sname in hidden_at_rest else 1.0
        vals = []
        for f in frames:
            gt = f['tint'] if len(f['tint']) == 4 else tuple(f['tint']) + (1.0,)
            ov = f['slot_rgba'].get(sname, (1.0, 1.0, 1.0, default_a))
            vals.append((
                clamp(gt[0] * ov[0]),
                clamp(gt[1] * ov[1]),
                clamp(gt[2] * ov[2]),
                clamp(gt[3] * ov[3]),
            ))
        if sname in always_key_slots or any(any(abs(c - 1.0) > 1e-3 for c in v) for v in vals):
            ks = _rk.reduce_keys(times, vals, (0.004,) * 4)
            slots[sname] = {'rgba': [{'time': round(times[k], 4), 'color': _rk.hexcol(*vals[k])} for k in ks]}

    for sl in slots.values():
        for arr in sl.values():
            if arr and arr[0].get('time') == 0:
                del arr[0]['time']
    return {'bones': bones, 'slots': slots}


def export_totem():
    rig, sk = _rk.load_rig()
    hidden_at_rest = set(getattr(R, 'HIDDEN_AT_REST', ()))
    additive_set = set(ADDITIVE_SLOTS)
    for sl in rig['slots']:
        if sl['name'] in additive_set:
            sl['blend'] = 'additive'
            sl['color'] = 'ffffff00'
        elif sl['name'] in hidden_at_rest:
            sl['color'] = 'ffffff00'

    A = importlib.import_module('anims')
    ga = getattr(R, 'GLOW_ALPHA', 0.96)
    anim_json = {}
    allframes = {}
    idle, idle_state = simulate_totem(sk, A, 'idle_loop', *A.ANIMS['idle_loop'])
    allframes['idle_loop'] = idle
    anim_json['idle_loop'] = build_anim_totem(sk, rig, idle, ga)
    for name, (dur, loop) in A.ANIMS.items():
        if name == 'idle_loop':
            continue
        fr, _ = simulate_totem(
            sk, A, name, dur, loop,
            init=idle_state if name not in getattr(A, 'COLD_START', ()) else None,
        )
        allframes[name] = fr
        anim_json[name] = build_anim_totem(sk, rig, fr, ga)

    bones = []
    for b in rig['bones']:
        e = {'name': b['name']}
        if b['parent']:
            e['parent'] = b['parent']
        lx, ly = sk.local[b['name']]
        if abs(lx) > 1e-6:
            e['x'] = round(lx, 2)
        if abs(ly) > 1e-6:
            e['y'] = round(ly, 2)
        bones.append(e)

    # Tight setup bounds from visible solid body slots ONLY (excluding hidden VFX & wide corona halo!)
    exclude_bounds = hidden_at_rest | {'moon_orb_glow', 'eye_lunar_glow'}
    allw = np.array([
        _rk.S(p)
        for sname, m in rig['mesh'].items()
        if sname not in exclude_bounds
        for p in m['world']
    ])
    x0, y0 = allw.min(0)
    x1, y1 = allw.max(0)
    skel = {
        'skeleton': {
            'hash': NAME.replace('_', '') + '2',
            'spine': '4.2.0',
            'x': round(float(x0), 2),
            'y': round(float(y0), 2),
            'width': round(float(x1 - x0), 2),
            'height': round(float(y1 - y0), 2),
            'images': './',
            'audio': '',
        },
        'bones': bones,
        'slots': rig['slots'],
        'skins': [{'name': 'default', 'attachments': rig['attachments']}],
        'animations': anim_json,
    }
    json.dump(skel, open(f'out/{NAME}.json', 'w'), separators=(',', ':'))
    pickle.dump(allframes, open('out/frames.pkl', 'wb'))
    print('Exported Spine JSON:', {k: len(v) for k, v in allframes.items()})


def build_and_export():
    _rk.build()
    export_totem()


if __name__ == '__main__':
    cmd = sys.argv[1]
    if cmd == 'build':
        _rk.build()
    elif cmd == 'export':
        export_totem()
    elif cmd == 'render':
        _rk.render_cli(sys.argv[2:])
