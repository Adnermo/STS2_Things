"""One-command Moon Totem V2 Spine 4.2 build, package & visual validation pipeline.

Usage:
    python tools/MoonTotemRig/build_rig.py
"""
from __future__ import annotations

import os
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
os.chdir(HERE)
sys.path.insert(0, str(HERE.parent / 'CaveMawRig'))
sys.path.insert(0, str(HERE))

import extract_parts
import rigkit
import package
import validate_motion


def main() -> None:
    print('=== [1/4] Extracting Moon Totem V2 multi-tier parts & Act 3 Frost VFX ===')
    extract_parts.main()

    print('\n=== [2/4] Building Spine 4.2 atlas, meshes & exporting 9 animations ===')
    rigkit.build_and_export()

    print('\n=== [3/4] Packaging Spine 4.2 assets into STS2_Things/animations/monsters/moon_totem/ ===')
    package.main()

    print('\n=== [4/4] Validating 60Hz motion & rendering 16-pose preview_sheet.png ===')
    validate_motion.main()


if __name__ == '__main__':
    main()
