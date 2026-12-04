"""One-command end-to-end builder for ThingsCoalbellyFurnace (燃煤胃炉) Spine 4.2 rig."""
from __future__ import annotations

import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
PY = sys.executable


def run(script: str, *args: str) -> None:
    cmd = [PY, '-X', 'utf8', str(HERE / script), *args]
    print('>>>', ' '.join(cmd))
    subprocess.run(cmd, cwd=str(HERE), check=True)


if __name__ == '__main__':
    run('extract_parts.py')
    run('rigkit.py', 'build')
    run('rigkit.py', 'export')
    run('package.py')
    run('validate_motion.py')
