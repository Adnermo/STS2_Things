"""Build the runtime selection from approved masters; never modifies the masters.

Usage: python scripts/prepare-depths-music.py --inputs <integration-inputs.json>
Requires ffmpeg on PATH, or --ffmpeg <executable>.
"""
import argparse
import hashlib
import json
from pathlib import Path
import subprocess

p = argparse.ArgumentParser()
p.add_argument('--inputs', type=Path, required=True)
p.add_argument('--ffmpeg', default='ffmpeg')
args = p.parse_args()
root = Path(__file__).resolve().parents[1]
out = root / 'music/depths/release02'
out.mkdir(parents=True, exist_ok=True)
selection = json.loads(args.inputs.read_text(encoding='utf-8-sig'))
manifest = {'format': 'Ogg Vorbis quality 9, 48000 Hz stereo; no gain/trim/resample', 'assets': {}}
for role, asset in selection['assets'].items():
    if not asset['enabled_by_default']:
        continue
    src = Path(asset['source'])
    assert hashlib.sha256(src.read_bytes()).hexdigest() == asset['sha256'], src
    dest = out / (role + '.ogg')
    subprocess.run([args.ffmpeg, '-v', 'error', '-y', '-i', str(src), '-map_metadata', '-1',
                    '-c:a', 'libvorbis', '-q:a', '9', str(dest)], check=True)
    # Decode to PCM to verify encoder delay/padding has not changed the musical timeline.
    result = subprocess.run([args.ffmpeg, '-v', 'error', '-i', str(dest), '-f', 's16le', '-'],
                            check=True, stdout=subprocess.PIPE)
    frames = len(result.stdout) // 4
    assert frames == asset['frames'], (role, frames, asset['frames'])
    manifest['assets'][role] = {
        'path': 'res://music/depths/release02/' + dest.name,
        'master_sha256': asset['sha256'], 'runtime_sha256': hashlib.sha256(dest.read_bytes()).hexdigest(),
        'frames': frames, 'sample_rate': asset['sample_rate'], 'loop': asset['loop'],
        'bytes': dest.stat().st_size,
    }
target = root / 'docs/depths-music-assets.json'
target.write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
print(target)
