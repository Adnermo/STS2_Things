"""Export LanternFish animations straight into a baseline `.spjson` without requiring `parts/`.

Constructs the bone hierarchy and animation-relevant slot list directly from the baseline
`lantern_fish.spjson`, runs `rigkit.simulate()` + `rigkit.build_anim()` on `anims.py`,
attaches `anims.EVENTS`, and replaces ONLY `animations` and `events` so `skeleton`, `bones`
(including `ARROW_HIT`), `slots` (including `ARROW_HIT_BACK`/`ARROW_HIT_FRONT`), and `skins`
remain 100% byte-identical to baseline.

Usage:
    python export_from_spjson.py [--baseline PATH] [--out PATH] [--deploy] [--optimize]
"""
from __future__ import annotations

import argparse
import importlib
import json
import math
import os
import subprocess
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
REPO_ROOT = HERE.parents[1]
DEFAULT_DEPLOY = REPO_ROOT / 'STS2_Things' / 'animations' / 'monsters' / 'lantern_fish' / 'lantern_fish.spjson'
DEFAULT_OUT = HERE / 'out' / 'lantern_fish.spjson'
OPTIMIZER = REPO_ROOT / 'scripts' / 'optimize_spjson.py'


class JsonSkel:
    """Drop-in `rigkit.Skel` initialized straight from Spine JSON `bones`."""

    def __init__(self, json_bones: list[dict]):
        self.bones = [{'name': b['name'], 'parent': b.get('parent')} for b in json_bones]
        self.idx = {b['name']: i for i, b in enumerate(self.bones)}
        self.parent = {b['name']: b['parent'] for b in self.bones}
        self.local = {
            b['name']: (float(b.get('x', 0.0)), float(b.get('y', 0.0)))
            for b in json_bones
        }
        self.setup: dict[str, tuple[float, float]] = {}
        for b in self.bones:
            n = b['name']
            p = b['parent']
            lx, ly = self.local[n]
            if p is None:
                self.setup[n] = (lx, ly)
            else:
                px, py = self.setup[p]
                self.setup[n] = (px + lx, py + ly)

    def world(self, pose: dict) -> dict[str, np.ndarray]:
        W: dict[str, np.ndarray] = {}
        for b in self.bones:
            n = b['name']
            r, dx, dy, sx, sy = pose.get(n, (0.0, 0.0, 0.0, 1.0, 1.0))
            lx, ly = self.local[n]
            rad = math.radians(r)
            c, s = math.cos(rad), math.sin(rad)
            M = np.array([
                [c * sx, -s * sy, lx + dx],
                [s * sx, c * sy, ly + dy],
                [0.0, 0.0, 1.0],
            ], dtype=np.float64)
            W[n] = M if b['parent'] is None else W[b['parent']] @ M
        return W


def build_animations_from_baseline(base_data: dict) -> tuple[dict, dict]:
    """Run `rigkit.simulate` + `rigkit.build_anim` using baseline bone/slot definitions."""
    prev_cwd = os.getcwd()
    os.chdir(HERE)
    if str(HERE) not in sys.path:
        sys.path.insert(0, str(HERE))
    try:
        rigdef = importlib.reload(importlib.import_module('rigdef'))
        rigkit = importlib.reload(importlib.import_module('rigkit'))
        anims_mod = importlib.reload(importlib.import_module('anims'))

        sk = JsonSkel(base_data['bones'])
        glow_names = set(getattr(rigdef, 'GLOW_OF', {}).keys())
        # Only expose textured slots (`skin` + glow slots) so `ARROW_HIT_*` slots stay untinted.
        anim_slots = [
            s for s in base_data['slots']
            if s.get('attachment') is not None or s['name'] in glow_names
        ]
        rig = {'slots': anim_slots}
        glow_alpha = getattr(rigdef, 'GLOW_ALPHA', 0.85)

        anim_json: dict = {}
        idle_frames, idle_state = rigkit.simulate(
            sk, anims_mod, 'idle_loop', *anims_mod.ANIMS['idle_loop']
        )
        anim_json['idle_loop'] = rigkit.build_anim(sk, rig, idle_frames, glow_alpha)

        cold = set(getattr(anims_mod, 'COLD_START', ()))
        for name, (dur, loop) in anims_mod.ANIMS.items():
            if name == 'idle_loop':
                continue
            fr, _ = rigkit.simulate(
                sk, anims_mod, name, dur, loop,
                init=None if name in cold else idle_state,
            )
            anim_json[name] = rigkit.build_anim(sk, rig, fr, glow_alpha)

        # Remove empty `slots` dicts if any, and attach exact animation events
        for name, ad in anim_json.items():
            if not ad.get('slots'):
                ad.pop('slots', None)
            if name in anims_mod.EVENTS:
                ad['events'] = [
                    {'time': round(float(tm), 4), 'name': ev}
                    for ev, tm in anims_mod.EVENTS[name]
                ]

        events_decl = {
            ev: {}
            for ev_list in anims_mod.EVENTS.values()
            for ev, _ in ev_list
        }
        return events_decl, anim_json
    finally:
        os.chdir(prev_cwd)


def export_spjson(baseline_path: Path, out_path: Path, optimize: bool = False) -> None:
    base = json.loads(baseline_path.read_text(encoding='utf-8'))
    events_decl, anim_json = build_animations_from_baseline(base)

    # Preserve exact top-level key order and keep skeleton/bones/slots/skins untouched!
    out_data = {}
    for k, v in base.items():
        if k == 'events':
            out_data[k] = events_decl
        elif k == 'animations':
            out_data[k] = anim_json
        else:
            out_data[k] = v
    if 'events' not in out_data:
        out_data['events'] = events_decl
    if 'animations' not in out_data:
        out_data['animations'] = anim_json

    # Strict byte-identical check on structural sections
    for section in ('skeleton', 'bones', 'slots', 'skins'):
        assert json.dumps(out_data[section], separators=(',', ':')) == json.dumps(
            base[section], separators=(',', ':')
        ), f'Structural section {section} diverged!'

    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(out_data, separators=(',', ':')), encoding='utf-8', newline='\n')
    print(f'Wrote {out_path} ({out_path.stat().st_size:,} bytes, {len(anim_json)} animations)')

    if optimize and OPTIMIZER.exists():
        cmd = [sys.executable, str(OPTIMIZER), str(out_path), '--verify']
        res = subprocess.run(cmd, check=False)
        if res.returncode != 0:
            raise SystemExit(res.returncode)


def main() -> int:
    ap = argparse.ArgumentParser(description='Export LanternFish Spine 4.2 animations from baseline .spjson.')
    ap.add_argument('--baseline', type=Path, default=DEFAULT_DEPLOY)
    ap.add_argument('--out', type=Path, default=DEFAULT_OUT)
    ap.add_argument('--deploy', action='store_true', help='Also write/optimize directly to deployed lantern_fish.spjson')
    ap.add_argument('--optimize', action='store_true', help='Run scripts/optimize_spjson.py --verify for Spine 4.2 Bezier curves')
    args = ap.parse_args()

    export_spjson(args.baseline, args.out, optimize=args.optimize)
    if args.deploy and args.out.resolve() != DEFAULT_DEPLOY.resolve():
        DEFAULT_DEPLOY.write_bytes(args.out.read_bytes())
        print(f'Deployed {DEFAULT_DEPLOY} ({DEFAULT_DEPLOY.stat().st_size:,} bytes)')
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
