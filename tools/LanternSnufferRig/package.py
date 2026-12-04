"""Package ThingsLanternSnuffer Spine 4.2 assets into STS2_Things/animations/monsters/lantern_snuffer/
(exact canonical mod resource layout matching ArsonistRig, SunTotemRig, and export_presets.cfg!)."""
from __future__ import annotations

import json
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
sys.path.insert(0, str(HERE))

from anims import EVENTS  # noqa: E402

KEY = 'lantern_snuffer'
DEST = ROOT / 'STS2_Things/animations/monsters' / KEY
DEST.mkdir(parents=True, exist_ok=True)
RES = f'res://STS2_Things/animations/monsters/{KEY}'


def main() -> None:
    data = json.loads((HERE / 'out' / f'{KEY}.json').read_text('utf-8'))

    # Attach Spine 4.2 events table & per-animation event keys
    all_event_names = sorted({ev for evs in EVENTS.values() for ev, _ in evs})
    data['events'] = {ev: {} for ev in all_event_names}
    for clip, evs in EVENTS.items():
        data['animations'][clip]['events'] = [{'time': t, 'name': ev} for ev, t in evs]

    spjson_text = json.dumps(data, separators=(',', ':'))
    (DEST / f'{KEY}.spjson').write_text(spjson_text, encoding='utf-8', newline='\n')

    atlas = (HERE / 'out' / f'{KEY}.atlas').read_text('utf-8')
    (DEST / f'{KEY}.atlas').write_text(atlas, encoding='utf-8', newline='\n')
    shutil.copy2(HERE / 'out' / f'{KEY}.png', DEST / f'{KEY}.png')

    (DEST / f'{KEY}.spatlas').write_text(
        json.dumps(
            {
                'source_path': f'{RES}/{KEY}.atlas',
                'atlas_data': atlas,
                'normal_texture_prefix': 'n',
                'specular_texture_prefix': 's',
            },
            separators=(',', ':'),
        ),
        encoding='utf-8',
        newline='\n',
    )

    (DEST / f'{KEY}_skel_data.tres').write_text(
        f'''[gd_resource type="SpineSkeletonDataResource" load_steps=3 format=3]

[ext_resource type="SpineAtlasResource" path="{RES}/{KEY}.spatlas" id="1_atlas"]
[ext_resource type="SpineSkeletonFileResource" path="{RES}/{KEY}.spjson" id="2_skeleton"]

[resource]
atlas_res = ExtResource("1_atlas")
skeleton_file_res = ExtResource("2_skeleton")
default_mix = 0.12
''',
        encoding='utf-8',
        newline='\n',
    )

    print(
        f'Packaged {KEY} -> {DEST}\n'
        f'  spine={data["skeleton"]["spine"]}, bones={len(data["bones"])}, '
        f'slots={len(data["slots"])}, animations={len(data["animations"])}, '
        f'events={list(data["events"].keys())}'
    )


if __name__ == '__main__':
    main()
