"""
Overgrowth Branch-Hanging Monsters Rig Builder -> Spine 4.2 + Godot 4.5.1

Exports `hanging_worm` (+ `moss` skin), `hanging_cocoon`, and `bloodwing_moth`
from modular biomechanically articulated rig specs (`rig_worm`, `rig_cocoon`,
`rig_moth`) into `.spjson`, `.spatlas`/`.atlas`, `.png`, `_skel_data.tres`,
and generates compliant CreatureVisuals `.tscn` scenes.
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

ROOT = HERE.parents[1]
PARTS_ROOT = HERE / 'parts'
OUT_ROOT = HERE / 'out'
ANIM_DEST = ROOT / 'STS2_Things/animations/monsters'
SCENES_DEST = ROOT / 'scenes/creature_visuals'

from rigkit import build_and_export
from rig_worm import build_hanging_worm_spec
from rig_cocoon import build_hanging_cocoon_spec
from rig_moth import build_bloodwing_moth_spec


# ==============================================================================
# CREATURE VISUAL .TSCN GENERATOR (STRICT verify_project.py COMPLIANCE!)
# ==============================================================================
SCENE_SPECS = [
    dict(
        key='hanging_worm',
        node_name='HangingWorm',
        scale=(0.26, 0.26),
        hang_h=456.0,
        bestiary_y=310.0,
        bounds=(-90.0, -456.0, 90.0, -196.0),
        center=(0, -326),
        intent=(0, -508),
        orb=(0, -430),
        talk=(-105, -350),
    ),
    dict(
        key='hanging_cocoon',
        node_name='HangingCocoon',
        scale=(0.27, 0.27),
        hang_h=466.0,
        bestiary_y=310.0,
        bounds=(-105.0, -466.0, 105.0, -176.0),
        center=(0, -320),
        intent=(0, -514),
        orb=(0, -436),
        talk=(-120, -340),
    ),
    dict(
        key='bloodwing_moth',
        node_name='BloodwingMoth',
        scale=(0.32, 0.32),
        hang_h=466.0,
        bestiary_y=270.0,
        bounds=(-145.0, -466.0, 145.0, -106.0),
        center=(0, -290),
        intent=(0, -514),
        orb=(0, -436),
        talk=(-150, -310),
    ),
]


def write_creature_visual_scenes() -> None:
    SCENES_DEST.mkdir(parents=True, exist_ok=True)
    for cfg in SCENE_SPECS:
        key_name = cfg['key']
        sx, sy = cfg['scale']
        hh = cfg['hang_h']
        by = cfg['bestiary_y']
        bl, bt, br, bb = cfg['bounds']
        cx, cy = cfg['center']
        ix, iy = cfg['intent']
        ox, oy = cfg['orb']
        tx, ty = cfg['talk']
        tscn = f'''[gd_scene load_steps=3 format=3]

[ext_resource type="Script" path="res://STS2_Things/Visuals/NHangingCreatureVisuals.cs" id="1"]
[ext_resource type="SpineSkeletonDataResource" path="res://STS2_Things/animations/monsters/{key_name}/{key_name}_skel_data.tres" id="2"]

[node name="{cfg['node_name']}" type="Node2D"]
script = ExtResource("1")
BaseSpineScale = Vector2({sx}, {sy})
DefaultHangHeight = {hh}
BestiaryCenterOffsetY = {by}

[node name="Visuals" type="SpineSprite" parent="."]
unique_name_in_owner = true
position = Vector2(0, {-int(hh)})
scale = Vector2({sx}, {sy})
skeleton_data_res = ExtResource("2")
preview_skin = "default"
preview_animation = "idle_loop"
preview_frame = false

[node name="Bounds" type="Control" parent="."]
unique_name_in_owner = true
offset_left = {bl}
offset_top = {bt}
offset_right = {br}
offset_bottom = {bb}
mouse_filter = 2

[node name="CenterPos" type="Marker2D" parent="."]
unique_name_in_owner = true
position = Vector2({cx}, {cy})

[node name="IntentPos" type="Marker2D" parent="."]
unique_name_in_owner = true
position = Vector2({ix}, {iy})

[node name="OrbPos" type="Marker2D" parent="."]
unique_name_in_owner = true
position = Vector2({ox}, {oy})

[node name="TalkPos" type="Marker2D" parent="."]
unique_name_in_owner = true
position = Vector2({tx}, {ty})
'''
        path = SCENES_DEST / f'{key_name}.tscn'
        path.write_text(tscn, encoding='utf-8', newline='\n')
        print(f'[scene] Wrote {path}')


def main() -> None:
    specs = [
        build_hanging_worm_spec(),
        build_hanging_cocoon_spec(),
        build_bloodwing_moth_spec(),
    ]
    summaries = []
    for spec in specs:
        s = build_and_export(
            spec,
            parts_dir=PARTS_ROOT / spec.name,
            out_dir=OUT_ROOT / spec.name,
            dest_dir=ANIM_DEST / spec.name,
        )
        summaries.append(s)
    write_creature_visual_scenes()
    (OUT_ROOT / 'build_summary.json').write_text(json.dumps(summaries, indent=2), encoding='utf-8')
    print('ALL 3 OVERGROWTH HANGING RIGS & SCENES BUILT SUCCESSFULLY!')


if __name__ == '__main__':
    main()
