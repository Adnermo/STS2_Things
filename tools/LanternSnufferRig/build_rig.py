"""One-command full V2.5 build, package & 60Hz motion validation/preview runner for ThingsLanternSnuffer."""
from __future__ import annotations

import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent


def run_step(args: list[str]) -> None:
    print(f'\n=== RUN: {" ".join(args)} ===')
    subprocess.run([sys.executable, *args], cwd=str(HERE), check=True)


def main() -> None:
    run_step(['extract_parts.py'])
    run_step(['rigkit.py', 'build'])
    run_step(['rigkit.py', 'export'])
    run_step(['package.py'])
    run_step(['render_preview.py'])
    print('\n=== LanternSnufferRig V2.5 full build + package + preview COMPLETE! ===')


if __name__ == '__main__':
    main()
