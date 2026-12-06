#!/usr/bin/env python3
"""Prepare the dedicated loop-clean Rest Site BGM WAV & Godot .import (QOA compress/mode=2)
for Act 3 "The Journey" (征程) dual rest-site scenes:
  - Coastal Waiting Station (res://scenes/rest_site/things_journey_rest_site.tscn)
  - Broken Sky-Bridge Corridor (res://scenes/rest_site/things_journey_corridor_rest_site.tscn)

Master source (archived under source_assets/music/journey/):
  journey_rest_site_master.mp3
    Track:  陽だまりにて和む猫 (Cat Relaxing in the Sun)
    Artist: Falcom Sound Team J.D.K.
    Album:  英雄伝説 空の軌跡FC Evolution オリジナルサウンドトラック

Mastering goals (strict timbre preservation):
  - Keep native 44,100 Hz stereo PCM16 (no unnecessary resampling).
  - ZERO EQ, ZERO dynamic compression, ZERO clipping/limiting distortion.
  - Trim only the 120 ms of leading digital silence before the first acoustic guitar transient
    (~141 ms), applying a 4 ms cosine ramp so entry starts cleanly with zero pluck truncation.
  - Preserve the full performance through the complete final acoustic guitar cadence and natural
    hall reverb tail (out to ~212.40 s, already below -66 dBFS), followed by a gentle 1.2 s
    cosine tail to exact digital zero plus a ~0.8 s quiet breath before Forward loop wrap
    so long campfire stays transition peacefully with wrap_jump = [0, 0].
  - Apply uniform linear gain targeting -21.5 LUFS integrated loudness (played at -4.5 dB
    authored gain when campfire is lit -> ~-26.0 LUFS effective, and gently ducked -3.5 dB
    -> ~-29.5 LUFS under moonlight once the campfire goes out).
  - Frame count aligned to QOA 20-sample slices (Godot AudioStreamWAV compress/mode=2).

Fast incremental mode (default for build.ps1):
  Verifies WAV, .import, QOA alignment, and master size/SHA-256 manifest in <0.05 s.
  Pass --force to re-decode and re-master from journey_rest_site_master.mp3.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import subprocess
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SRC_ARCHIVE_DIR = ROOT / "source_assets" / "music" / "journey"
OUT_DIR = ROOT / "music" / "journey"
MASTER_MP3 = SRC_ARCHIVE_DIR / "journey_rest_site_master.mp3"
MANIFEST_PATH = SRC_ARCHIVE_DIR / "rest_site_music_manifest.json"
OUT_WAV = OUT_DIR / "journey_rest_site_theme.wav"
OUT_IMPORT = OUT_DIR / "journey_rest_site_theme.wav.import"

REL_RES = "res://music/journey/journey_rest_site_theme.wav"
SAMPLE_RATE = 44_100
CHANNELS = 2
QOA_SLICE_SAMPLES = 20

# Trim leading digital silence [0.000..0.120s]; first transient sits at ~0.141s.
TRIM_START_SEC = 0.120
# Keep the entire piece through its final chord reverb tail (drops below -70 dBFS at 212.38s).
TRIM_END_SEC = 212.450
INTRO_RAMP_SEC = 0.004
OUTRO_FADE_SEC = 1.200
LOOP_BREATH_SILENCE_SEC = 0.800

TARGET_LUFS = -21.5
PEAK_CEILING_DB = -2.0
PIPELINE_VERSION = 1


def file_sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def measure_integrated_lufs_wav(path: Path) -> tuple[float, float]:
    out = subprocess.check_output(
        [
            "ffmpeg",
            "-hide_banner",
            "-i",
            str(path),
            "-vn",
            "-af",
            "ebur128=peak=true",
            "-f",
            "null",
            "-",
        ],
        stderr=subprocess.STDOUT,
    ).decode("utf-8", "replace")
    i_matches = re.findall(r"^\s*I:\s*(-?\d+(?:\.\d+)?)\s*LUFS", out, flags=re.MULTILINE)
    pk_matches = re.findall(r"^\s*Peak:\s*(-?\d+(?:\.\d+)?)\s*dBFS", out, flags=re.MULTILINE)
    if not i_matches:
        raise RuntimeError(f"Failed to parse integrated LUFS for {path}")
    lufs = float(i_matches[-1])
    tp = float(pk_matches[-1]) if pk_matches else float("nan")
    return lufs, tp


def decode_master_f64(path: Path) -> np.ndarray:
    raw = subprocess.check_output(
        [
            "ffmpeg",
            "-v",
            "error",
            "-i",
            str(path),
            "-vn",
            "-f",
            "f64le",
            "-ac",
            str(CHANNELS),
            "-ar",
            str(SAMPLE_RATE),
            "pipe:1",
        ]
    )
    return np.frombuffer(raw, dtype="<f8").reshape(-1, CHANNELS).copy()


def build_import_text() -> str:
    md5_hex = hashlib.md5(REL_RES.encode("utf-8")).hexdigest()
    uid_seed = hashlib.sha1(REL_RES.encode("utf-8")).hexdigest()[:12]
    sample_dest = f"res://.godot/imported/{OUT_WAV.name}-{md5_hex}.sample"
    return f"""[remap]

importer="wav"
type="AudioStreamWAV"
uid="uid://jrst{uid_seed}"
path="{sample_dest}"

[deps]

source_file="{REL_RES}"
dest_files=["{sample_dest}"]

[params]

force/8_bit=false
force/mono=false
force/max_rate=false
force/max_rate_hz=44100
edit/trim=false
edit/normalize=false
edit/loop_mode=2
edit/loop_begin=0
edit/loop_end=-1
compress/mode=2
"""


def fast_verify() -> bool:
    if not (MASTER_MP3.is_file() and OUT_WAV.is_file() and OUT_IMPORT.is_file() and MANIFEST_PATH.is_file()):
        return False
    try:
        manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return False

    if manifest.get("pipeline_version") != PIPELINE_VERSION:
        return False
    if manifest.get("master_size") != MASTER_MP3.stat().st_size:
        return False
    if manifest.get("master_sha256") != file_sha256(MASTER_MP3):
        return False
    if manifest.get("out_size") != OUT_WAV.stat().st_size:
        return False

    with wave.open(str(OUT_WAV), "rb") as w:
        if (
            w.getnchannels() != CHANNELS
            or w.getsampwidth() != 2
            or w.getframerate() != SAMPLE_RATE
            or w.getnframes() != manifest.get("frames")
            or w.getnframes() % QOA_SLICE_SAMPLES != 0
        ):
            return False

    expected_import = build_import_text()
    if OUT_IMPORT.read_text(encoding="utf-8") != expected_import:
        OUT_IMPORT.write_text(expected_import, encoding="utf-8", newline="\n")

    print(
        f"JOURNEY_REST_SITE_MUSIC_OK (cached) frames={manifest['frames']} "
        f"dur={manifest['duration_sec']:.3f}s lufs={manifest['integrated_lufs']:.2f} "
        f"rms={manifest['rms_dbfs']:.2f}dBFS tp={manifest['true_peak_dbfs']:.2f}dBFS"
    )
    return True


def master_track() -> int:
    SRC_ARCHIVE_DIR.mkdir(parents=True, exist_ok=True)
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    if not MASTER_MP3.is_file():
        raise FileNotFoundError(f"Journey rest-site master audio not found: {MASTER_MP3}")

    src_lufs, src_tp = measure_integrated_lufs_wav(MASTER_MP3)
    pcm = decode_master_f64(MASTER_MP3)

    s0 = int(round(TRIM_START_SEC * SAMPLE_RATE))
    s1 = min(len(pcm), int(round(TRIM_END_SEC * SAMPLE_RATE)))
    if s0 < 0 or s1 <= s0 + SAMPLE_RATE * 10:
        raise ValueError(f"Invalid trim window [{s0}, {s1}] for master length {len(pcm)}")

    body = pcm[s0:s1].copy()
    body -= np.mean(body, axis=0, keepdims=True)

    # Gentle 4 ms cosine ramp-in across residual floor prior to first guitar transient.
    r_in = min(len(body), int(round(INTRO_RAMP_SEC * SAMPLE_RATE)))
    if r_in > 0:
        ramp = 0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, r_in, endpoint=False, dtype=np.float64))
        body[:r_in] *= ramp[:, None]

    # Smooth 1.2 s cosine fade across the quiet reverb tail (already below -60 dBFS) to exact 0.
    r_out = min(len(body), int(round(OUTRO_FADE_SEC * SAMPLE_RATE)))
    if r_out > 0:
        fade = 0.5 + 0.5 * np.cos(np.linspace(0.0, np.pi, r_out, endpoint=True, dtype=np.float64))
        body[-r_out:] *= fade[:, None]

    # Append a serene quiet breath before Forward loop wrap, aligned to QOA 20-sample slices.
    breath_frames = int(round(LOOP_BREATH_SILENCE_SEC * SAMPLE_RATE))
    total_frames = len(body) + breath_frames
    rem = total_frames % QOA_SLICE_SAMPLES
    if rem != 0:
        breath_frames += QOA_SLICE_SAMPLES - rem
        total_frames = len(body) + breath_frames

    out = np.zeros((total_frames, CHANNELS), dtype=np.float64)
    out[: len(body)] = body

    # Pure uniform linear gain targeting -21.5 LUFS (no dynamic compression / EQ / color).
    gain_db = TARGET_LUFS - src_lufs
    peak_before_db = 20.0 * np.log10(float(np.max(np.abs(out))) + 1e-12)
    if peak_before_db + gain_db > PEAK_CEILING_DB:
        gain_db = PEAK_CEILING_DB - peak_before_db
    out *= 10.0 ** (gain_db / 20.0)

    # Enforce exact zero endpoints so Forward loop transition is mathematically click-free.
    out[0, :] = 0.0
    out[-1, :] = 0.0

    # Mild TPDF dither (only on active non-silent region) for clean 16-bit PCM quantization.
    rng = np.random.default_rng(20261206)
    dither = (rng.random(body.shape) - rng.random(body.shape)) / 32768.0
    active_mask = np.max(np.abs(out[: len(body)]), axis=1, keepdims=True) > 1e-6
    out[: len(body)] += np.where(active_mask, dither, 0.0)

    pcm16 = np.round(np.clip(out, -1.0, 1.0) * 32767.0).astype("<i2")
    pcm16[0, :] = 0
    pcm16[-1, :] = 0

    with wave.open(str(OUT_WAV), "wb") as w:
        w.setnchannels(CHANNELS)
        w.setsampwidth(2)
        w.setframerate(SAMPLE_RATE)
        w.writeframes(pcm16.tobytes())

    OUT_IMPORT.write_text(build_import_text(), encoding="utf-8", newline="\n")

    # Verify exact integrated LUFS & true peak of emitted WAV.
    final_lufs, final_tp = measure_integrated_lufs_wav(OUT_WAV)
    final_rms = 20.0 * np.log10(float(np.sqrt(np.mean((pcm16.astype(np.float64) / 32768.0) ** 2))) + 1e-12)
    final_pk = 20.0 * np.log10(float(np.max(np.abs(pcm16.astype(np.float64) / 32768.0))) + 1e-12)
    wrap_jump = np.abs(pcm16[0].astype(np.int32) - pcm16[-1].astype(np.int32)).tolist()

    manifest = {
        "pipeline_version": PIPELINE_VERSION,
        "title": "陽だまりにて和む猫",
        "artist": "Falcom Sound Team J.D.K.",
        "album": "英雄伝説 空の軌跡FC Evolution オリジナルサウンドトラック",
        "master_file": MASTER_MP3.relative_to(ROOT).as_posix(),
        "master_size": MASTER_MP3.stat().st_size,
        "master_sha256": file_sha256(MASTER_MP3),
        "out_file": OUT_WAV.relative_to(ROOT).as_posix(),
        "out_size": OUT_WAV.stat().st_size,
        "out_sha256": file_sha256(OUT_WAV),
        "sample_rate": SAMPLE_RATE,
        "channels": CHANNELS,
        "frames": int(len(pcm16)),
        "duration_sec": round(len(pcm16) / SAMPLE_RATE, 6),
        "trim_start_sec": TRIM_START_SEC,
        "trim_end_sec": TRIM_END_SEC,
        "loop_breath_sec": round(breath_frames / SAMPLE_RATE, 6),
        "source_lufs": round(src_lufs, 3),
        "source_true_peak_dbfs": round(src_tp, 3),
        "applied_linear_gain_db": round(gain_db, 3),
        "integrated_lufs": round(final_lufs, 3),
        "true_peak_dbfs": round(final_tp, 3),
        "rms_dbfs": round(final_rms, 3),
        "sample_peak_dbfs": round(final_pk, 3),
        "wrap_jump": wrap_jump,
    }
    MANIFEST_PATH.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")

    print(
        f"JOURNEY_REST_SITE_MUSIC_READY frames={len(pcm16)} dur={len(pcm16)/SAMPLE_RATE:.3f}s "
        f"gain={gain_db:+.2f}dB lufs={final_lufs:.2f} rms={final_rms:.2f}dBFS "
        f"pk={final_pk:.2f}dBFS tp={final_tp:.2f}dBFS wrap_jump={wrap_jump} "
        f"qoa_aligned={len(pcm16) % QOA_SLICE_SAMPLES == 0}"
    )
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--force", action="store_true", help="Force re-decode and re-master from source MP3.")
    args = parser.parse_args()
    if not args.force and fast_verify():
        return 0
    return master_track()


if __name__ == "__main__":
    raise SystemExit(main())
