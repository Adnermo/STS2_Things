#!/usr/bin/env python3
"""Prepare vanilla-bank-faithful Act 3 "Journey" (征程) dual-route adaptive BGM WAV stems
and Godot .wav.import files (QOA compress/mode=2) for:
  - Coastal Railway (铁道 / 老式列车): source_assets/music/journey/masters/journey_train_master.wav
      <- D:\\Download\\Locomotive Dissonance.wav (~112.50 BPM, 4/4, C#m/Dm dark rail symphony, 154.76s)
  - Sky Corridor (长廊 / 暮色悬廊): source_assets/music/journey/masters/journey_corridor_master.wav
      <- D:\\Download\\Twilight Corridor.wav (~90.9 BPM solemn pulse, slow drifting symphony, 212.40s)

Mirrors vanilla STS2 v0.114.0 act3_a1.bank / act3_a2.bank vertical layer structure:
  - journey_corridor_intro.wav    : Progress=0 (Init / Ancient room) ethereal bass-cleared sky-cloud loop
  - journey_train_combat.wav      : Progress=1 (Enemy) full railway combat stem (hardware loop_begin intro!)
  - journey_train_explore.wav     : Progress=5/7 (Treasure/CombatEnd/Map) warm LPF NonCombat (exact 1:1 frames!)
  - journey_train_unknown.wav     : Progress=4 (Unknown/Event) HPSS drum-softened hazy reverb stem (exact 1:1!)
  - journey_corridor_combat.wav   : Progress=1 (Enemy) full twilight corridor combat stem (sub-sculpted clarity)
  - journey_corridor_explore.wav  : Progress=5/7 (Treasure/CombatEnd/Map) warm LPF NonCombat (exact 1:1 frames!)
  - journey_corridor_unknown.wav  : Progress=4 (Unknown/Event) HPSS drum-softened floating cloud stem (exact 1:1!)

Pure-NumPy + stdlib (zero SciPy dependency; compatible with build.ps1 codex-primary-runtime).
NOTE: Leaves existing music/journey/journey_rest_site_theme.wav untouched.

Fast incremental mode (default for build.ps1):
    Verifies all 7 WAVs, .import files, exact 1:1 frame parity per route, hardware loop_begin,
    and master size/mtime signature in <0.1s. Pass --force to rebuild from masters.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import shutil
import subprocess
import tempfile
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SAMPLE_RATE = 48_000
QOA_SLICE_SAMPLES = 20

MASTERS_DIR = ROOT / "source_assets" / "music" / "journey" / "masters"
OUT_DIR = ROOT / "music" / "journey"
MANIFEST_PATH = ROOT / "source_assets" / "music" / "journey" / "sync_manifest.json"
CHART_PATH = ROOT / "docs" / "previews" / "journey-dual-route-act-bgm.png"

DOWNLOAD_FALLBACKS = {
    "train": Path(r"D:\Download\Locomotive Dissonance.wav"),
    "corridor": Path(r"D:\Download\Twilight Corridor.wav"),
}

# Canonical QOA-20-aligned anchors
# Train (Locomotive Dissonance, 112.50 BPM, 1 bar = 2.13333s):
#   0.133s -> 12.949s = 6-bar ominous locomotive startup intro (unedited, hardware loop_begin)
#   12.949s -> 145.173s = 62-bar relentless loop (chroma_sim = 0.978 between head & tail downbeats!)
TRAIN_START_SEC = 0.133
TRAIN_LOOP_BEGIN_SEC = 12.949
TRAIN_LOOP_END_SEC = 145.173
TRAIN_XFADE_SEC = 0.110

# Corridor (Twilight Corridor, ~90.9 BPM / 1.32s solemn pulse, 212.40s):
#   1.600s -> 207.800s = 206.20s seamless contrabass-drone loop (preserves 97.1% of the 3:32 symphony!)
CORRIDOR_LOOP_START_SEC = 1.600
CORRIDOR_LOOP_END_SEC = 207.800
CORRIDOR_XFADE_SEC = 2.200

# Corridor Init (Progress=0 Ancient room ethereal floating harmonic cloud loop):
CORRIDOR_INTRO_START_SEC = 2.000
CORRIDOR_INTRO_END_SEC = 34.000
CORRIDOR_INTRO_XFADE_SEC = 3.200

def align_qoa(frames: int) -> int:
    return int(round(frames / QOA_SLICE_SAMPLES)) * QOA_SLICE_SAMPLES

TRAIN_INTRO_FRAMES = align_qoa(int(round((TRAIN_LOOP_BEGIN_SEC - TRAIN_START_SEC) * SAMPLE_RATE)))
TRAIN_LOOP_FRAMES = align_qoa(int(round((TRAIN_LOOP_END_SEC - TRAIN_LOOP_BEGIN_SEC) * SAMPLE_RATE)))
TRAIN_TOTAL_FRAMES = TRAIN_INTRO_FRAMES + TRAIN_LOOP_FRAMES

CORRIDOR_TOTAL_FRAMES = align_qoa(int(round((CORRIDOR_LOOP_END_SEC - CORRIDOR_LOOP_START_SEC) * SAMPLE_RATE)))
CORRIDOR_INTRO_FRAMES = align_qoa(int(round((CORRIDOR_INTRO_END_SEC - CORRIDOR_INTRO_START_SEC) * SAMPLE_RATE)))

EXPECTED_STEMS = (
    ("journey_corridor_intro.wav",    "jrci", CORRIDOR_INTRO_FRAMES, 0),
    ("journey_train_combat.wav",      "jrtc", TRAIN_TOTAL_FRAMES,    TRAIN_INTRO_FRAMES),
    ("journey_train_explore.wav",     "jrte", TRAIN_TOTAL_FRAMES,    TRAIN_INTRO_FRAMES),
    ("journey_train_unknown.wav",     "jrtu", TRAIN_TOTAL_FRAMES,    TRAIN_INTRO_FRAMES),
    ("journey_corridor_combat.wav",   "jrcc", CORRIDOR_TOTAL_FRAMES, 0),
    ("journey_corridor_explore.wav",  "jrce", CORRIDOR_TOTAL_FRAMES, 0),
    ("journey_corridor_unknown.wav",  "jrcu", CORRIDOR_TOTAL_FRAMES, 0),
)

# Target stereo RMS (dBFS) calibrated directly to vanilla Glory 3-A (-20.8 / -25.9 / -27.0) & 3-B (-22.6 / -25.9 / -26.8)
# Mod runtime adds -4.5 dB authored volume gain consistently across all custom BGM controllers.
TARGET_RMS_DB = {
    "journey_corridor_intro.wav":   -30.5,
    "journey_train_combat.wav":     -20.5,
    "journey_train_explore.wav":    -25.2,
    "journey_train_unknown.wav":    -26.2,
    "journey_corridor_combat.wav":  -21.3,
    "journey_corridor_explore.wav": -25.5,
    "journey_corridor_unknown.wav": -26.6,
}

PIPELINE_VERSION = 2


def script_signature() -> dict:
    script_bytes = Path(__file__).read_bytes()
    masters = {}
    for key in ("train", "corridor"):
        p = MASTERS_DIR / f"journey_{key}_master.wav"
        st = p.stat()
        masters[key] = {"size": st.st_size, "mtime_ns": st.st_mtime_ns}
    return {
        "version": PIPELINE_VERSION,
        "script_size": len(script_bytes),
        "script_sha1": hashlib.sha1(script_bytes).hexdigest()[:16],
        "train_intro_frames": TRAIN_INTRO_FRAMES,
        "train_total_frames": TRAIN_TOTAL_FRAMES,
        "corridor_total_frames": CORRIDOR_TOTAL_FRAMES,
        "corridor_intro_frames": CORRIDOR_INTRO_FRAMES,
        "masters": masters,
    }


def ensure_masters() -> None:
    MASTERS_DIR.mkdir(parents=True, exist_ok=True)
    for key, fb in DOWNLOAD_FALLBACKS.items():
        dst = MASTERS_DIR / f"journey_{key}_master.wav"
        if not dst.is_file() and fb.is_file():
            shutil.copy2(fb, dst)
        if not dst.is_file():
            raise FileNotFoundError(f"Missing Journey Act master WAV: {dst}")


def verify_cached() -> bool:
    if not MANIFEST_PATH.is_file():
        return False
    try:
        manifest = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
    except Exception:
        return False
    if manifest.get("signature") != script_signature():
        return False
    for fn, _, exp_frames, exp_lb in EXPECTED_STEMS:
        wp = OUT_DIR / fn
        ip = OUT_DIR / f"{fn}.import"
        if not wp.is_file() or not ip.is_file():
            return False
        with wave.open(str(wp), "rb") as w:
            if w.getframerate() != SAMPLE_RATE or w.getnchannels() != 2 or w.getsampwidth() != 2:
                return False
            if w.getnframes() != exp_frames:
                return False
        imp_txt = ip.read_text(encoding="utf-8")
        if (
            "edit/loop_mode=2" not in imp_txt
            or f"edit/loop_begin={exp_lb}" not in imp_txt
            or "compress/mode=2" not in imp_txt
        ):
            return False
    return True


def load_wav_f32(path: Path) -> np.ndarray:
    with wave.open(str(path), "rb") as w:
        sr, ch, sw, nf = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
        if sr != SAMPLE_RATE or sw != 2:
            raise ValueError(f"{path}: expected 48kHz PCM16, got {sr}Hz {sw*8}-bit")
        raw = w.readframes(nf)
    arr = np.frombuffer(raw, dtype=np.int16).astype(np.float32) / 32768.0
    if ch == 1:
        arr = np.column_stack([arr, arr])
    else:
        arr = arr.reshape(-1, ch)[:, :2]
    arr -= arr.mean(axis=0, keepdims=True)
    return arr


def save_wav_i16(path: Path, stereo: np.ndarray) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    pcm = np.clip(np.round(stereo * 32767.0), -32768, 32767).astype(np.int16)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SAMPLE_RATE)
        w.writeframes(np.ascontiguousarray(pcm).tobytes())


def write_wav_import(fn: str, uid_prefix: str, loop_begin: int) -> None:
    res_path = f"res://music/journey/{fn}"
    h = hashlib.md5(res_path.encode("utf-8")).hexdigest()
    uid_body = hashlib.sha1(f"{uid_prefix}:{res_path}".encode("utf-8")).hexdigest()[:12]
    uid = f"uid://{uid_prefix}{uid_body}"
    content = f"""[remap]

importer="wav"
type="AudioStreamWAV"
uid="{uid}"
path="res://.godot/imported/{fn}-{h}.sample"

[deps]

source_file="{res_path}"
dest_files=["res://.godot/imported/{fn}-{h}.sample"]

[params]

force/8_bit=false
force/mono=false
force/max_rate=false
force/max_rate_hz=44100
edit/trim=false
edit/normalize=false
edit/loop_mode=2
edit/loop_begin={loop_begin}
edit/loop_end=-1
compress/mode=2
"""
    (OUT_DIR / f"{fn}.import").write_text(content, encoding="utf-8", newline="\n")


# ---------------------------------------------------------------------------
# Pure-NumPy Zero-Phase Bilinear Biquad / Butterworth Filtering
# ---------------------------------------------------------------------------
def biquad_mag_sq(freqs: np.ndarray, b0: float, b1: float, b2: float, a0: float, a1: float, a2: float) -> np.ndarray:
    w = 2.0 * np.pi * freqs / SAMPLE_RATE
    cw = np.cos(w)
    sw = np.sin(w)
    c2w = np.cos(2.0 * w)
    s2w = np.sin(2.0 * w)
    nr = b0 + b1 * cw + b2 * c2w
    ni = -b1 * sw - b2 * s2w
    dr = a0 + a1 * cw + a2 * c2w
    di = -a1 * sw - a2 * s2w
    return (nr * nr + ni * ni) / np.maximum(dr * dr + di * di, 1e-30)


def butter2_lpf_gain(freqs: np.ndarray, fc: float, passes: int = 2) -> np.ndarray:
    w0 = 2.0 * np.pi * fc / SAMPLE_RATE
    cw = np.cos(w0)
    alpha = np.sin(w0) / np.sqrt(2.0)
    b0 = (1.0 - cw) * 0.5
    b1 = 1.0 - cw
    b2 = (1.0 - cw) * 0.5
    a0 = 1.0 + alpha
    a1 = -2.0 * cw
    a2 = 1.0 - alpha
    ms = biquad_mag_sq(freqs, b0, b1, b2, a0, a1, a2)
    return np.power(ms, passes * 0.5)


def butter2_hpf_gain(freqs: np.ndarray, fc: float, passes: int = 2) -> np.ndarray:
    w0 = 2.0 * np.pi * fc / SAMPLE_RATE
    cw = np.cos(w0)
    alpha = np.sin(w0) / np.sqrt(2.0)
    b0 = (1.0 + cw) * 0.5
    b1 = -(1.0 + cw)
    b2 = (1.0 + cw) * 0.5
    a0 = 1.0 + alpha
    a1 = -2.0 * cw
    a2 = 1.0 - alpha
    ms = biquad_mag_sq(freqs, b0, b1, b2, a0, a1, a2)
    g = np.power(ms, passes * 0.5)
    g[0] = 0.0
    return g


def low_shelf_gain(freqs: np.ndarray, fc: float, db_total: float, slope: float = 0.85) -> np.ndarray:
    if abs(db_total) < 1e-4:
        return np.ones_like(freqs)
    A = 10.0 ** (db_total / 40.0)
    w0 = 2.0 * np.pi * fc / SAMPLE_RATE
    cw = np.cos(w0)
    sw = np.sin(w0)
    alpha = sw * 0.5 * np.sqrt((A + 1.0 / A) * (1.0 / slope - 1.0) + 2.0)
    sq = 2.0 * np.sqrt(A) * alpha
    b0 = A * ((A + 1.0) - (A - 1.0) * cw + sq)
    b1 = 2.0 * A * ((A - 1.0) - (A + 1.0) * cw)
    b2 = A * ((A + 1.0) - (A - 1.0) * cw - sq)
    a0 = (A + 1.0) + (A - 1.0) * cw + sq
    a1 = -2.0 * ((A - 1.0) + (A + 1.0) * cw)
    a2 = (A + 1.0) + (A - 1.0) * cw - sq
    return np.sqrt(biquad_mag_sq(freqs, b0, b1, b2, a0, a1, a2))


def high_shelf_gain(freqs: np.ndarray, fc: float, db_total: float, slope: float = 0.85) -> np.ndarray:
    if abs(db_total) < 1e-4:
        return np.ones_like(freqs)
    A = 10.0 ** (db_total / 40.0)
    w0 = 2.0 * np.pi * fc / SAMPLE_RATE
    cw = np.cos(w0)
    sw = np.sin(w0)
    alpha = sw * 0.5 * np.sqrt((A + 1.0 / A) * (1.0 / slope - 1.0) + 2.0)
    sq = 2.0 * np.sqrt(A) * alpha
    b0 = A * ((A + 1.0) + (A - 1.0) * cw + sq)
    b1 = -2.0 * A * ((A - 1.0) + (A + 1.0) * cw)
    b2 = A * ((A + 1.0) + (A - 1.0) * cw - sq)
    a0 = (A + 1.0) - (A - 1.0) * cw + sq
    a1 = 2.0 * ((A - 1.0) - (A + 1.0) * cw)
    a2 = (A + 1.0) - (A - 1.0) * cw - sq
    return np.sqrt(biquad_mag_sq(freqs, b0, b1, b2, a0, a1, a2))


def peaking_bell_gain(freqs: np.ndarray, fc: float, db_total: float, q: float = 0.7) -> np.ndarray:
    if abs(db_total) < 1e-4:
        return np.ones_like(freqs)
    A = 10.0 ** (db_total / 40.0)
    w0 = 2.0 * np.pi * fc / SAMPLE_RATE
    cw = np.cos(w0)
    alpha = np.sin(w0) / (2.0 * q)
    b0 = 1.0 + alpha * A
    b1 = -2.0 * cw
    b2 = 1.0 - alpha * A
    a0 = 1.0 + alpha / A
    a1 = -2.0 * cw
    a2 = 1.0 - alpha / A
    return np.sqrt(biquad_mag_sq(freqs, b0, b1, b2, a0, a1, a2))


def apply_zero_phase_eq(stereo: np.ndarray, gain_fn) -> np.ndarray:
    n = len(stereo)
    pad = 16384
    nfft = 1 << (n + 2 * pad - 1).bit_length()
    freqs = np.fft.rfftfreq(nfft, 1.0 / SAMPLE_RATE)
    H = gain_fn(freqs).astype(np.float64)
    out = np.empty_like(stereo, dtype=np.float32)
    for ch in range(2):
        x = np.pad(stereo[:, ch].astype(np.float64), (pad, pad), mode="reflect")
        X = np.fft.rfft(x, n=nfft)
        y = np.fft.irfft(X * H, n=nfft)
        out[:, ch] = y[pad : pad + n].astype(np.float32)
    return out


# ---------------------------------------------------------------------------
# Pure-NumPy Chunked STFT Harmonic-Percussive Separation (HPSS) for Unknown/Intro
# ---------------------------------------------------------------------------
def median_1d_axis0(arr: np.ndarray, k: int) -> np.ndarray:
    r = k // 2
    padded = np.pad(arr, ((r, r), (0, 0)), mode="edge")
    win = np.lib.stride_tricks.sliding_window_view(padded, k, axis=0)  # (T, F, k)
    return np.partition(win, r, axis=2)[:, :, r]


def median_1d_axis1(arr: np.ndarray, k: int) -> np.ndarray:
    r = k // 2
    padded = np.pad(arr, ((0, 0), (r, r)), mode="edge")
    win = np.lib.stride_tricks.sliding_window_view(padded, k, axis=1)  # (T, F, k)
    return np.partition(win, r, axis=2)[:, :, r]


def hpss_harmonic_blend(
    stereo: np.ndarray,
    blend_harm: float = 0.78,
    nfft: int = 2048,
    hop: int = 512,
    k_time: int = 17,
    k_freq: int = 15,
    power: float = 1.8,
) -> np.ndarray:
    """Memory-bounded pure-NumPy STFT Wiener HPSS.
    Preserves exact 0.0-sample phase latency and blends with dry audio to prevent watery artifacts."""
    n = len(stereo)
    pad = nfft
    win = np.hanning(nfft).astype(np.float32)
    win_sq = win * win
    r_t = k_time // 2
    chunk_frames = 1200

    out = np.zeros((n + 2 * pad, 2), dtype=np.float32)
    for ch in range(2):
        x = np.pad(stereo[:, ch], (pad, pad), mode="reflect")
        n_frames = (len(x) - nfft) // hop + 1
        norm = np.zeros(len(x), dtype=np.float32)
        acc = np.zeros(len(x), dtype=np.float32)

        # Compute full magnitude in float32 (~80 MB for 212s track)
        f_idx = np.arange(nfft)[None, :]
        for c0 in range(0, n_frames, chunk_frames):
            c1 = min(n_frames, c0 + chunk_frames)
            e0 = max(0, c0 - r_t)
            e1 = min(n_frames, c1 + r_t)
            starts = np.arange(e0, e1)[:, None] * hop
            frames = x[starts + f_idx] * win[None, :]
            spec = np.fft.rfft(frames, axis=1)
            mag = np.abs(spec).astype(np.float32)

            H = median_1d_axis0(mag, k_time)
            P = median_1d_axis1(mag, k_freq)
            Hp = np.power(H, power)
            Pp = np.power(P, power)
            mask = Hp / (Hp + Pp + 1e-12)
            # Slice back to inner [c0..c1]
            lo = c0 - e0
            hi = lo + (c1 - c0)
            m_inner = (1.0 - blend_harm) + blend_harm * mask[lo:hi]
            spec_h = spec[lo:hi] * m_inner
            recon = np.fft.irfft(spec_h, n=nfft, axis=1).astype(np.float32) * win[None, :]
            for k_i in range(c1 - c0):
                pos = (c0 + k_i) * hop
                acc[pos : pos + nfft] += recon[k_i]
                norm[pos : pos + nfft] += win_sq
        out[:, ch] = acc / np.maximum(norm, 1e-6)
    return out[pad : pad + n]


# ---------------------------------------------------------------------------
# Pure-NumPy Zero-Latency Stereo Velvet-Noise Concert Hall Reverb
# ---------------------------------------------------------------------------
def add_velvet_hall(
    stereo: np.ndarray,
    wet: float = 0.22,
    rt60: float = 1.8,
    predelay_ms: float = 22.0,
    seed: int = 20261206,
    lpf_hz: float = 2600.0,
    hpf_hz: float = 210.0,
) -> np.ndarray:
    """Adds subtle decorrelated acoustic hall tail without shifting dry attack timing (0.0 ms latency)."""
    rng = np.random.default_rng(seed)
    ir_len = int(round(min(rt60 * 1.15, 2.8) * SAMPLE_RATE))
    pre = int(round(predelay_ms * 0.001 * SAMPLE_RATE))
    grid = 32  # ~1500 impulses/sec -> silky smooth dense tail
    ir = np.zeros((ir_len, 2), dtype=np.float64)
    t_axis = np.arange(ir_len, dtype=np.float64) / SAMPLE_RATE
    decay = np.exp(-6.907755 * np.maximum(0.0, t_axis - predelay_ms * 0.001) / rt60)
    # Soft fade-in over first 40ms of tail
    attack_n = int(0.040 * SAMPLE_RATE)
    env = decay.copy()
    env[:pre] = 0.0
    a_end = min(ir_len, pre + attack_n)
    env[pre:a_end] *= np.linspace(0.0, 1.0, a_end - pre)

    for ch in range(2):
        n_cells = (ir_len - pre) // grid
        offsets = pre + np.arange(n_cells) * grid + rng.integers(0, grid, size=n_cells)
        signs = rng.choice([-1.0, 1.0], size=n_cells)
        ir[offsets, ch] = signs * env[offsets]

    # Band-limit IR to warm dark stone hall character
    ir_nfft = 1 << (ir_len * 2 - 1).bit_length()
    ir_f = np.fft.rfftfreq(ir_nfft, 1.0 / SAMPLE_RATE)
    ir_H = butter2_hpf_gain(ir_f, hpf_hz, passes=2) * butter2_lpf_gain(ir_f, lpf_hz, passes=2)
    for ch in range(2):
        ir[:, ch] = np.fft.irfft(np.fft.rfft(ir[:, ch], n=ir_nfft) * ir_H, n=ir_nfft)[:ir_len]
        rms_ir = np.sqrt(np.sum(ir[:, ch] ** 2)) + 1e-12
        ir[:, ch] /= rms_ir

    # Overlap-add convolution with slight M/S cross-feed for organic hall depth
    n = len(stereo)
    dry_m = stereo.mean(axis=1).astype(np.float64)
    dry_s = (stereo[:, 0] - stereo[:, 1]).astype(np.float64) * 0.5
    src_ch = [dry_m + 0.55 * dry_s, dry_m - 0.55 * dry_s]
    blk = 131072
    cnfft = 1 << (blk + ir_len - 1).bit_length()
    wet_buf = np.zeros((n, 2), dtype=np.float32)
    for ch in range(2):
        IR_F = np.fft.rfft(ir[:, ch], n=cnfft)
        y = np.zeros(n + ir_len, dtype=np.float64)
        s = src_ch[ch]
        for pos in range(0, n, blk):
            seg = s[pos : min(n, pos + blk)]
            conv = np.fft.irfft(np.fft.rfft(seg, n=cnfft) * IR_F, n=cnfft)
            end = min(len(y), pos + len(seg) + ir_len - 1)
            y[pos:end] += conv[: end - pos]
        wet_buf[:, ch] = y[:n].astype(np.float32)

    dry_w = float(np.sqrt(max(0.0, 1.0 - wet * wet * 0.5)))
    return (stereo * dry_w + wet_buf * wet).astype(np.float32)


# ---------------------------------------------------------------------------
# Phase-Correlated Loop Wrapping & Soft Mastering
# ---------------------------------------------------------------------------
def refine_wrap_offset(mono: np.ndarray, loop_start: int, loop_end: int, xf: int, max_shift: int) -> int:
    """Finds micro-offset (in samples) maximizing cross-correlation across the loop wrap window."""
    pre = mono[max(0, loop_start - xf) : loop_start]
    if len(pre) < xf:
        return 0
    pre_n = pre / (np.linalg.norm(pre) + 1e-12)
    best_corr = -2.0
    best_d = 0
    # Coarse step 4 samples, then fine step 1 sample
    for d in range(-max_shift, max_shift + 1, 4):
        e = loop_end + d
        if e - xf < 0 or e > len(mono):
            continue
        tail = mono[e - xf : e]
        c = float(np.dot(pre_n, tail / (np.linalg.norm(tail) + 1e-12)))
        if c > best_corr:
            best_corr = c
            best_d = d
    for d in range(best_d - 4, best_d + 5):
        e = loop_end + d
        if e - xf < 0 or e > len(mono):
            continue
        tail = mono[e - xf : e]
        c = float(np.dot(pre_n, tail / (np.linalg.norm(tail) + 1e-12)))
        if c > best_corr:
            best_corr = c
            best_d = d
    return best_d


def xfade_tail_to_pre(seg: np.ndarray, pre_seg: np.ndarray) -> np.ndarray:
    """Blends last len(pre_seg) samples of seg seamlessly into pre_seg (equal-power cosine/sine)."""
    xf = len(pre_seg)
    u = np.linspace(0.0, 1.0, xf, dtype=np.float32)[:, None]
    w_out = np.cos(0.5 * np.pi * u)
    w_in = np.sin(0.5 * np.pi * u)
    out = seg.copy()
    out[-xf:] = seg[-xf:] * w_out + pre_seg * w_in
    return out


def master_gain_limit(stereo: np.ndarray, target_rms_db: float, ceil_db: float = -2.5) -> np.ndarray:
    """Scales stereo RMS to target_rms_db and applies transparent soft-knee tanh ceiling."""
    cur_rms = float(np.sqrt(np.mean(stereo.astype(np.float64) ** 2)) + 1e-12)
    target_lin = 10.0 ** (target_rms_db / 20.0)
    y = stereo.astype(np.float64) * (target_lin / cur_rms)
    ceil = 10.0 ** (ceil_db / 20.0)
    knee = ceil * 0.78
    ay = np.abs(y)
    over = ay > knee
    if np.any(over):
        span = ceil - knee
        y[over] = np.sign(y[over]) * (knee + span * np.tanh((ay[over] - knee) / span))
    return y.astype(np.float32)


def measure_stem(stereo: np.ndarray, loop_begin: int, name: str) -> dict:
    mono = stereo.mean(axis=1).astype(np.float64)
    rms_st = 20.0 * np.log10(np.sqrt(np.mean(stereo.astype(np.float64) ** 2)) + 1e-12)
    pk = 20.0 * np.log10(np.max(np.abs(stereo)) + 1e-12)
    crest = pk - rms_st
    # 2s short-term DR
    hop = SAMPLE_RATE * 2
    w_rms = [20.0 * np.log10(np.sqrt(np.mean(stereo[i : i + hop] ** 2)) + 1e-12) for i in range(0, len(stereo) - hop + 1, hop)]
    act = [v for v in w_rms if v > rms_st - 18.0]
    dr = float(np.percentile(act, 95) - np.percentile(act, 10)) if len(act) >= 4 else 0.0
    # Spectrum
    nfft = 8192
    win = np.hanning(nfft)
    acc = np.zeros(nfft // 2 + 1)
    cnt = 0
    for i in range(0, len(mono) - nfft, SAMPLE_RATE // 2):
        acc += np.abs(np.fft.rfft(mono[i : i + nfft] * win)) ** 2
        cnt += 1
    acc /= max(1, cnt)
    freqs = np.fft.rfftfreq(nfft, 1.0 / SAMPLE_RATE)
    tot = acc.sum() + 1e-20
    cent = float((freqs * acc).sum() / tot)
    r85 = float(freqs[np.searchsorted(np.cumsum(acc) / tot, 0.85)])
    def bp(lo: float, hi: float) -> float:
        m = (freqs >= lo) & (freqs < hi)
        return float(100.0 * acc[m].sum() / tot)
    pcm = np.clip(np.round(stereo * 32767.0), -32768, 32767).astype(np.int32)
    jump = [int(abs(pcm[loop_begin, 0] - pcm[-1, 0])), int(abs(pcm[loop_begin, 1] - pcm[-1, 1]))]
    return {
        "filename": name,
        "frames": int(len(stereo)),
        "dur_s": round(len(stereo) / SAMPLE_RATE, 3),
        "loop_begin": int(loop_begin),
        "loop_span_s": round((len(stereo) - loop_begin) / SAMPLE_RATE, 3),
        "rms_db": round(float(rms_st), 2),
        "peak_db": round(float(pk), 2),
        "crest_db": round(float(crest), 2),
        "dr_db": round(dr, 2),
        "cent_hz": round(cent, 1),
        "r85_hz": round(r85, 1),
        "sub_pct": round(bp(20, 60), 2),
        "bass_pct": round(bp(60, 150), 2),
        "lowmid_pct": round(bp(150, 400), 2),
        "mid_pct": round(bp(400, 1200), 2),
        "himid_pct": round(bp(1200, 3500), 2),
        "pres_pct": round(bp(3500, 8000), 3),
        "air_pct": round(bp(8000, 20000), 4),
        "wrap_jump": jump,
    }


def export_mp3(stereo: np.ndarray, out_mp3: Path, tmp_dir: Path) -> None:
    tp = tmp_dir / (out_mp3.stem + ".wav")
    save_wav_i16(tp, stereo)
    subprocess.run(
        ["ffmpeg", "-y", "-v", "error", "-i", str(tp), "-c:a", "libmp3lame", "-b:a", "192k", str(out_mp3)],
        check=True,
    )
    tp.unlink(missing_ok=True)


def make_beep_sep(freq: float = 880.0) -> np.ndarray:
    tn = np.arange(int(0.07 * SAMPLE_RATE), dtype=np.float32) / SAMPLE_RATE
    bp = np.repeat((0.055 * (np.sin(np.pi * tn / 0.07) ** 2) * np.sin(2.0 * np.pi * freq * tn))[:, None], 2, axis=1)
    gap = np.zeros((int(0.32 * SAMPLE_RATE), 2), dtype=np.float32)
    return np.vstack([gap, bp, gap])


def eq_xfade_same_pos(a: np.ndarray, b: np.ndarray, t0_s: float, seg_a_s: float, xf_s: float, seg_b_s: float) -> np.ndarray:
    i0 = int(round(t0_s * SAMPLE_RATE))
    na = int(round(seg_a_s * SAMPLE_RATE))
    nxf = int(round(xf_s * SAMPLE_RATE))
    nb = int(round(seg_b_s * SAMPLE_RATE))
    u = np.linspace(0.0, 1.0, nxf, dtype=np.float32)[:, None]
    p1 = a[i0 : i0 + na]
    p2 = a[i0 + na : i0 + na + nxf] * np.cos(0.5 * np.pi * u) + b[i0 + na : i0 + na + nxf] * np.sin(0.5 * np.pi * u)
    p3 = b[i0 + na + nxf : i0 + na + nxf + nb]
    return np.vstack([p1, p2, p3])


def render_audition_reels(stems: dict[str, np.ndarray], aud_dir: Path) -> None:
    aud_dir.mkdir(parents=True, exist_ok=True)
    sep = make_beep_sep()
    with tempfile.TemporaryDirectory() as td:
        tmp = Path(td)
        # Reel 1: Train same-beat vertical layer transitions (Combat -> Explore -> Combat -> Unknown -> Combat)
        tc = stems["journey_train_combat.wav"]
        te = stems["journey_train_explore.wav"]
        tu = stems["journey_train_unknown.wav"]
        xf_s = 1.40
        r1 = np.vstack([
            tc[int(48.0 * SAMPLE_RATE) : int(54.5 * SAMPLE_RATE)],
            tc[int(54.5 * SAMPLE_RATE) : int(55.9 * SAMPLE_RATE)] * np.cos(0.5 * np.pi * np.linspace(0, 1, int(xf_s * SAMPLE_RATE), dtype=np.float32)[:, None])
            + te[int(54.5 * SAMPLE_RATE) : int(55.9 * SAMPLE_RATE)] * np.sin(0.5 * np.pi * np.linspace(0, 1, int(xf_s * SAMPLE_RATE), dtype=np.float32)[:, None]),
            te[int(55.9 * SAMPLE_RATE) : int(62.5 * SAMPLE_RATE)],
            te[int(62.5 * SAMPLE_RATE) : int(63.5 * SAMPLE_RATE)] * np.cos(0.5 * np.pi * np.linspace(0, 1, SAMPLE_RATE, dtype=np.float32)[:, None])
            + tc[int(62.5 * SAMPLE_RATE) : int(63.5 * SAMPLE_RATE)] * np.sin(0.5 * np.pi * np.linspace(0, 1, SAMPLE_RATE, dtype=np.float32)[:, None]),
            tc[int(63.5 * SAMPLE_RATE) : int(69.5 * SAMPLE_RATE)],
            tc[int(69.5 * SAMPLE_RATE) : int(71.0 * SAMPLE_RATE)] * np.cos(0.5 * np.pi * np.linspace(0, 1, int(1.5 * SAMPLE_RATE), dtype=np.float32)[:, None])
            + tu[int(69.5 * SAMPLE_RATE) : int(71.0 * SAMPLE_RATE)] * np.sin(0.5 * np.pi * np.linspace(0, 1, int(1.5 * SAMPLE_RATE), dtype=np.float32)[:, None]),
            tu[int(71.0 * SAMPLE_RATE) : int(78.5 * SAMPLE_RATE)],
            tu[int(78.5 * SAMPLE_RATE) : int(79.5 * SAMPLE_RATE)] * np.cos(0.5 * np.pi * np.linspace(0, 1, SAMPLE_RATE, dtype=np.float32)[:, None])
            + tc[int(78.5 * SAMPLE_RATE) : int(79.5 * SAMPLE_RATE)] * np.sin(0.5 * np.pi * np.linspace(0, 1, SAMPLE_RATE, dtype=np.float32)[:, None]),
            tc[int(79.5 * SAMPLE_RATE) : int(85.0 * SAMPLE_RATE)],
        ])
        export_mp3(r1, aud_dir / "reel1_train_vertical_layers.mp3", tmp)

        # Reel 2: Corridor Init -> Combat -> Explore -> Combat -> Unknown -> Combat + Interchange (Corridor -> Train)
        ci = stems["journey_corridor_intro.wav"]
        cc = stems["journey_corridor_combat.wav"]
        ce = stems["journey_corridor_explore.wav"]
        cu = stems["journey_corridor_unknown.wav"]
        u15 = np.linspace(0, 1, int(1.5 * SAMPLE_RATE), dtype=np.float32)[:, None]
        u18 = np.linspace(0, 1, int(1.8 * SAMPLE_RATE), dtype=np.float32)[:, None]
        r2 = np.vstack([
            ci[: int(7.0 * SAMPLE_RATE)],
            ci[int(7.0 * SAMPLE_RATE) : int(8.5 * SAMPLE_RATE)] * np.cos(0.5 * np.pi * u15)
            + cc[int(38.0 * SAMPLE_RATE) : int(39.5 * SAMPLE_RATE)] * np.sin(0.5 * np.pi * u15),
            cc[int(39.5 * SAMPLE_RATE) : int(46.0 * SAMPLE_RATE)],
            cc[int(46.0 * SAMPLE_RATE) : int(47.5 * SAMPLE_RATE)] * np.cos(0.5 * np.pi * u15)
            + ce[int(46.0 * SAMPLE_RATE) : int(47.5 * SAMPLE_RATE)] * np.sin(0.5 * np.pi * u15),
            ce[int(47.5 * SAMPLE_RATE) : int(54.0 * SAMPLE_RATE)],
            ce[int(54.0 * SAMPLE_RATE) : int(55.5 * SAMPLE_RATE)] * np.cos(0.5 * np.pi * u15)
            + cc[int(54.0 * SAMPLE_RATE) : int(55.5 * SAMPLE_RATE)] * np.sin(0.5 * np.pi * u15),
            cc[int(55.5 * SAMPLE_RATE) : int(61.5 * SAMPLE_RATE)],
            cc[int(61.5 * SAMPLE_RATE) : int(63.0 * SAMPLE_RATE)] * np.cos(0.5 * np.pi * u15)
            + cu[int(61.5 * SAMPLE_RATE) : int(63.0 * SAMPLE_RATE)] * np.sin(0.5 * np.pi * u15),
            cu[int(63.0 * SAMPLE_RATE) : int(71.0 * SAMPLE_RATE)],
            # Route interchange: Corridor Unknown -> Train Combat startup!
            cu[int(71.0 * SAMPLE_RATE) : int(72.8 * SAMPLE_RATE)] * np.cos(0.5 * np.pi * u18)
            + tc[: int(1.8 * SAMPLE_RATE)] * np.sin(0.5 * np.pi * u18),
            tc[int(1.8 * SAMPLE_RATE) : int(14.5 * SAMPLE_RATE)],
        ])
        export_mp3(r2, aud_dir / "reel2_corridor_layers_and_interchange.mp3", tmp)

        # Reel 3: All 7 loop wraps + Train Intro->Loop seam
        parts = [
            tc[TRAIN_INTRO_FRAMES - 3 * SAMPLE_RATE : TRAIN_INTRO_FRAMES + 3 * SAMPLE_RATE],
        ]
        for fn, _, _, lb in EXPECTED_STEMS:
            buf = stems[fn]
            parts.append(np.vstack([buf[-3 * SAMPLE_RATE :], buf[lb : lb + 3 * SAMPLE_RATE]]))
        r3 = parts[0]
        for p in parts[1:]:
            r3 = np.vstack([r3, sep, p])
        export_mp3(r3, aud_dir / "reel3_all_loop_wraps.mp3", tmp)
    print(f"Audition reels written to: {aud_dir}")


def render_chart(
    train_raw: np.ndarray,
    corr_raw: np.ndarray,
    stems: dict[str, np.ndarray],
    metrics: list[dict],
    out_path: Path,
) -> None:
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.patches import FancyBboxPatch

    plt.rcParams["font.sans-serif"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
    plt.rcParams["axes.unicode_minus"] = False

    bg = "#0E1117"
    panel = "#151A23"
    grid_c = "#262E3D"
    txt = "#E6EDF3"
    muted = "#94A3B8"
    c_train = "#38BDF8"
    c_train_e = "#0284C7"
    c_train_u = "#7DD3FC"
    c_corr = "#F472B6"
    c_corr_e = "#BE185D"
    c_corr_u = "#FBCFE8"
    c_init = "#A78BFA"
    c_van = "#FBBF24"

    fig = plt.figure(figsize=(16, 10.2), dpi=130, facecolor=bg)
    fig.suptitle(
        "第三幕「征程（The Journey）」双路线仿原版 Act 3 Bank 自适应 BGM 验收总览",
        color=txt, fontsize=15.0, fontweight="bold", y=0.976,
    )
    fig.text(
        0.5, 0.935,
        "7 轨 48 kHz QOA 垂直分层 · 铁道 Locomotive Dissonance (112.5 BPM · 6,961,920f 含 12.82s 零缝前奏) × 长廊 Twilight Corridor (~90.9 BPM · 9,897,600f) · 逐采样 1:1 等长",
        color=muted, fontsize=9.4, ha="center",
    )

    gs = fig.add_gridspec(3, 2, left=0.055, right=0.975, top=0.892, bottom=0.055, hspace=0.40, wspace=0.18, height_ratios=[1.0, 1.0, 1.05])

    def short_rms_curve(buf: np.ndarray, step_s: float = 0.5):
        hop = int(step_s * SAMPLE_RATE)
        n = len(buf) // hop
        t = (np.arange(n) + 0.5) * step_s
        r = [20.0 * np.log10(np.sqrt(np.mean(buf[i * hop : (i + 1) * hop] ** 2)) + 1e-12) for i in range(n)]
        return t, np.array(r)

    def spec_curve(buf: np.ndarray):
        mono = buf.mean(axis=1).astype(np.float64)
        nfft = 8192
        win = np.hanning(nfft)
        acc = np.zeros(nfft // 2 + 1)
        cnt = 0
        for i in range(0, len(mono) - nfft, SAMPLE_RATE):
            acc += np.abs(np.fft.rfft(mono[i : i + nfft] * win)) ** 2
            cnt += 1
        acc /= max(1, cnt)
        f = np.fft.rfftfreq(nfft, 1.0 / SAMPLE_RATE)
        db = 10.0 * np.log10(acc / (acc.max() + 1e-20) + 1e-12)
        # Smooth gently on log grid
        fg = np.geomspace(25.0, 18000.0, 260)
        vals = np.interp(fg, f, db)
        k = np.ones(7) / 7.0
        vals = np.convolve(np.pad(vals, 3, mode="edge"), k, mode="valid")
        return fg, vals

    # Panel 1: Train RMS timeline across 3 locked vertical layers
    ax1 = fig.add_subplot(gs[0, 0], facecolor=panel)
    for fn, col, lbl, lw in [
        ("journey_train_combat.wav", c_train, "Combat (-20.5 dB)", 1.35),
        ("journey_train_explore.wav", c_train_e, "Explore / NonCombat (-25.2 dB)", 1.1),
        ("journey_train_unknown.wav", c_train_u, "Unknown / Event (-26.2 dB)", 1.05),
    ]:
        t, r = short_rms_curve(stems[fn], 0.6)
        ax1.plot(t, r, color=col, lw=lw, label=lbl, alpha=0.92)
    lb_s = TRAIN_INTRO_FRAMES / SAMPLE_RATE
    ax1.axvline(lb_s, color=c_van, ls="--", lw=1.2, alpha=0.9)
    ax1.text(lb_s + 1.5, -13.5, f"loop_begin\n{lb_s:.2f}s (6b)", color=c_van, fontsize=7.8, va="top")
    ax1.set_title("① 铁道线 3 层同相响度包络（145.04s · 6,961,920 帧）", color=txt, fontsize=10.5, loc="left", pad=6)
    ax1.set_xlabel("时间 (s)", color=muted, fontsize=8.5)
    ax1.set_ylabel("RMS (dBFS)", color=muted, fontsize=8.5)
    ax1.set_ylim(-40, -11)
    ax1.set_xlim(0, TRAIN_TOTAL_FRAMES / SAMPLE_RATE)
    ax1.grid(True, color=grid_c, lw=0.6)
    ax1.tick_params(colors=muted, labelsize=8)
    ax1.legend(loc="lower right", fontsize=7.6, frameon=True, facecolor="#0E1117", edgecolor=grid_c, labelcolor=txt)

    # Panel 2: Corridor RMS timeline across 3 locked vertical layers
    ax2 = fig.add_subplot(gs[0, 1], facecolor=panel)
    for fn, col, lbl, lw in [
        ("journey_corridor_combat.wav", c_corr, "Combat (-21.3 dB)", 1.35),
        ("journey_corridor_explore.wav", c_corr_e, "Explore / NonCombat (-25.5 dB)", 1.1),
        ("journey_corridor_unknown.wav", c_corr_u, "Unknown / Event (-26.6 dB)", 1.05),
    ]:
        t, r = short_rms_curve(stems[fn], 0.8)
        ax2.plot(t, r, color=col, lw=lw, label=lbl, alpha=0.92)
    ax2.axvspan(0, 2.2, color=c_van, alpha=0.14)
    ax2.axvspan(CORRIDOR_TOTAL_FRAMES / SAMPLE_RATE - 2.2, CORRIDOR_TOTAL_FRAMES / SAMPLE_RATE, color=c_van, alpha=0.14)
    ax2.text(CORRIDOR_TOTAL_FRAMES / SAMPLE_RATE - 38, -13.3, "2.2s 等功率持续低音\n无缝回绕淡接", color=c_van, fontsize=7.6, va="top")
    ax2.set_title("② 长廊线 3 层同相响度包络（206.20s · 9,897,600 帧）", color=txt, fontsize=10.5, loc="left", pad=6)
    ax2.set_xlabel("时间 (s)", color=muted, fontsize=8.5)
    ax2.set_ylabel("RMS (dBFS)", color=muted, fontsize=8.5)
    ax2.set_ylim(-40, -11)
    ax2.set_xlim(0, CORRIDOR_TOTAL_FRAMES / SAMPLE_RATE)
    ax2.grid(True, color=grid_c, lw=0.6)
    ax2.tick_params(colors=muted, labelsize=8)
    ax2.legend(loc="lower right", fontsize=7.6, frameon=True, facecolor="#0E1117", edgecolor=grid_c, labelcolor=txt)

    # Panel 3: Train spectral differentiation (Raw vs Combat / Explore / Unknown)
    ax3 = fig.add_subplot(gs[1, 0], facecolor=panel)
    for buf, col, ls, lbl in [
        (train_raw, "#64748B", ":", "原始母带 (raw)"),
        (stems["journey_train_combat.wav"], c_train, "-", "Combat (全频滚降 >12.8k)"),
        (stems["journey_train_explore.wav"], c_train_e, "--", "Explore (LPF 720Hz 留温暖低频脉搏)"),
        (stems["journey_train_unknown.wav"], c_train_u, "-.", "Unknown (HPSS 柔鼓 + 轻去低频)"),
    ]:
        fg, db = spec_curve(buf)
        ax3.semilogx(fg, db, color=col, ls=ls, lw=1.4, label=lbl)
    ax3.set_title("③ 铁道线三层频谱分化（对照原版 Glory 3-A 分层）", color=txt, fontsize=10.5, loc="left", pad=6)
    ax3.set_xlabel("频率 (Hz)", color=muted, fontsize=8.5)
    ax3.set_ylabel("相对能量 (dB)", color=muted, fontsize=8.5)
    ax3.set_ylim(-68, 4)
    ax3.set_xlim(25, 18000)
    ax3.grid(True, which="both", color=grid_c, lw=0.5, alpha=0.8)
    ax3.tick_params(colors=muted, labelsize=8)
    ax3.legend(loc="lower left", fontsize=7.5, frameon=True, facecolor="#0E1117", edgecolor=grid_c, labelcolor=txt)

    # Panel 4: Corridor spectral differentiation (Raw vs Combat / Explore / Unknown / Init)
    ax4 = fig.add_subplot(gs[1, 1], facecolor=panel)
    for buf, col, ls, lbl in [
        (corr_raw, "#64748B", ":", "原始母带 (sub=21.2%)"),
        (stems["journey_corridor_combat.wav"], c_corr, "-", "Combat (清次声 + 托起英国管)"),
        (stems["journey_corridor_explore.wav"], c_corr_e, "--", "Explore (LPF 680Hz 暖底呼吸)"),
        (stems["journey_corridor_unknown.wav"], c_corr_u, "-.", "Unknown (HPSS + 抽低频悬空)"),
        (stems["journey_corridor_intro.wav"], c_init, "-", "Init 先古之民 (145–1250Hz 云层)"),
    ]:
        fg, db = spec_curve(buf)
        ax4.semilogx(fg, db, color=col, ls=ls, lw=1.35, label=lbl)
    ax4.set_title("④ 长廊线四层频谱分化（对照原版 Glory 3-B 分层）", color=txt, fontsize=10.5, loc="left", pad=6)
    ax4.set_xlabel("频率 (Hz)", color=muted, fontsize=8.5)
    ax4.set_ylabel("相对能量 (dB)", color=muted, fontsize=8.5)
    ax4.set_ylim(-68, 4)
    ax4.set_xlim(25, 18000)
    ax4.grid(True, which="both", color=grid_c, lw=0.5, alpha=0.8)
    ax4.tick_params(colors=muted, labelsize=8)
    ax4.legend(loc="lower left", fontsize=7.3, frameon=True, facecolor="#0E1117", edgecolor=grid_c, labelcolor=txt)

    # Panel 5 (bottom left): RMS & Rolloff85 bar chart vs Vanilla Glory 3-A / 3-B
    ax5 = fig.add_subplot(gs[2, 0], facecolor=panel)
    m_map = {m["filename"]: m for m in metrics}
    labels = [
        "Glory 3A\nCombat", "铁道\nCombat", "Glory 3B\nCombat", "长廊\nCombat",
        "Glory 3A\nExplore", "铁道\nExplore", "长廊\nExplore",
        "Glory 3B\nUnknown", "铁道\nUnknown", "长廊\nUnknown", "长廊\nInit",
    ]
    vals = [
        -20.8, m_map["journey_train_combat.wav"]["rms_db"],
        -22.6, m_map["journey_corridor_combat.wav"]["rms_db"],
        -25.9, m_map["journey_train_explore.wav"]["rms_db"],
        m_map["journey_corridor_explore.wav"]["rms_db"],
        -26.8, m_map["journey_train_unknown.wav"]["rms_db"],
        m_map["journey_corridor_unknown.wav"]["rms_db"],
        m_map["journey_corridor_intro.wav"]["rms_db"],
    ]
    cols = [c_van, c_train, c_van, c_corr, c_van, c_train_e, c_corr_e, c_van, c_train_u, c_corr_u, c_init]
    xs = np.arange(len(labels))
    bars = ax5.bar(xs, [v + 36.0 for v in vals], bottom=-36.0, color=cols, width=0.68, alpha=0.92, edgecolor="#0E1117")
    for x, v in zip(xs, vals):
        ax5.text(x, v + 0.45, f"{v:.1f}", color=txt, fontsize=7.2, ha="center", va="bottom", fontweight="bold")
    ax5.set_xticks(xs)
    ax5.set_xticklabels(labels, color=muted, fontsize=7.2)
    ax5.set_ylabel("立体声 RMS (dBFS)", color=muted, fontsize=8.5)
    ax5.set_ylim(-36, -17)
    ax5.set_title("⑤ 立体声响度层级对照（黄 = 原版 Act 3 Glory 基准）", color=txt, fontsize=10.5, loc="left", pad=6)
    ax5.grid(True, axis="y", color=grid_c, lw=0.6)
    ax5.tick_params(colors=muted, labelsize=8)

    # Panel 6 (bottom right): Runtime State Machine Diagram
    ax6 = fig.add_subplot(gs[2, 1], facecolor=panel)
    ax6.set_xlim(0, 10)
    ax6.set_ylim(0, 6)
    ax6.axis("off")
    ax6.set_title("⑥ JourneyActMusicController 状态机与双路线分流（零新增 Harmony）", color=txt, fontsize=10.5, loc="left", pad=6)

    def box(x, y, w, h, title, sub, ec, fc="#1B2230"):
        p = FancyBboxPatch((x, y), w, h, boxstyle="round,pad=0.10,rounding_size=0.18", lw=1.4, edgecolor=ec, facecolor=fc)
        ax6.add_patch(p)
        ax6.text(x + w / 2, y + h * 0.64, title, color=txt, fontsize=8.4, fontweight="bold", ha="center", va="center")
        ax6.text(x + w / 2, y + h * 0.28, sub, color=muted, fontsize=6.9, ha="center", va="center")

    box(0.25, 4.35, 2.35, 1.20, "Init (先古 / 行0)", "corridor_intro.wav\n145–1250Hz 悬空云", c_init)
    box(3.55, 4.35, 2.85, 1.20, "Combat (普通 / 弱敌)", "route_combat.wav\n0.75s 同拍等功率淡入", c_train)
    box(7.20, 4.35, 2.55, 1.20, "Explore (战后/宝箱/图)", "route_explore.wav\n1.65s 同拍低通呼出", c_corr_e)
    box(3.55, 2.35, 2.85, 1.20, "Unknown (? 奇遇事件)", "route_unknown.wav\n1.85s 同拍柔鼓朦胧", c_corr_u)
    box(0.25, 2.35, 2.35, 1.20, "跨线换乘记忆断点", "长廊 <-> 铁道 (1.80s)\n立交 / Crossroads / 靴", c_corr)
    box(0.25, 0.38, 2.95, 1.18, "FMOD 原生委托", "商店 (Prog 2/9)\n精英 (Prog 6/8)", c_van)
    box(3.55, 0.38, 2.85, 1.18, "RestSite 让路", "JourneyRestSiteMusic\n不误重启 Glory FMOD", "#34D399")
    box(6.75, 0.38, 3.00, 1.18, "Boss / Victory 让路", "日·月·曀 / 想象之兽\nArchitect 强制静默", "#FB7185")

    akw = dict(arrowstyle="<->", color="#94A3B8", lw=1.15, mutation_scale=10)
    akw1 = dict(arrowstyle="->", color="#94A3B8", lw=1.15, mutation_scale=10)
    ax6.annotate("", xy=(3.52, 4.95), xytext=(2.64, 4.95), arrowprops=akw1)
    ax6.annotate("", xy=(7.17, 4.95), xytext=(6.43, 4.95), arrowprops=akw)
    ax6.annotate("", xy=(4.98, 4.32), xytext=(4.98, 3.58), arrowprops=akw)
    ax6.annotate("", xy=(7.95, 4.32), xytext=(6.43, 2.95), arrowprops=akw)
    ax6.annotate("", xy=(3.52, 2.95), xytext=(2.64, 2.95), arrowprops=akw)
    ax6.text(5.0, 1.92, "同路线内严格 GetTimeSinceLastMix() 同拍切换 · 淡出即释放流（常驻 ≤ 2 轨 QOA）", color="#CBD5E1", fontsize=7.4, ha="center")

    out_path.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(out_path, facecolor=bg, dpi=130)
    plt.close(fig)
    print(f"Chart written to: {out_path} ({out_path.stat().st_size} bytes)")


def build_all(render_audition_dir: Path | None, do_chart: bool) -> None:
    ensure_masters()
    OUT_DIR.mkdir(parents=True, exist_ok=True)

    train_raw = load_wav_f32(MASTERS_DIR / "journey_train_master.wav")
    corr_raw = load_wav_f32(MASTERS_DIR / "journey_corridor_master.wav")

    print("[1/4] Filtering & separating Train (Locomotive Dissonance) layers...")
    train_c_full = apply_zero_phase_eq(
        train_raw,
        lambda f: (
            butter2_hpf_gain(f, 24.0, 2)
            * low_shelf_gain(f, 120.0, +1.4)
            * peaking_bell_gain(f, 1050.0, +0.9, 0.70)
            * high_shelf_gain(f, 4800.0, -2.6)
            * butter2_lpf_gain(f, 12800.0, 2)
        ),
    )
    train_e_full = apply_zero_phase_eq(
        train_raw,
        lambda f: (
            butter2_hpf_gain(f, 24.0, 2)
            * low_shelf_gain(f, 110.0, +1.0)
            * high_shelf_gain(f, 460.0, -3.2)
            * butter2_lpf_gain(f, 720.0, 2)
        ),
    )
    train_h = hpss_harmonic_blend(train_raw, blend_harm=0.80, k_time=17, k_freq=15, power=1.8)
    train_u_eq = apply_zero_phase_eq(
        train_h,
        lambda f: (
            butter2_hpf_gain(f, 88.0, 2)
            * low_shelf_gain(f, 165.0, -5.0)
            * high_shelf_gain(f, 2800.0, -2.5)
            * butter2_lpf_gain(f, 4200.0, 2)
        ),
    )
    train_u_full = add_velvet_hall(train_u_eq, wet=0.22, rt60=1.7, predelay_ms=20.0, seed=301)

    # Slice Train with IDENTICAL phase-refined loop end across all 3 layers!
    tr_s = int(round(TRAIN_START_SEC * SAMPLE_RATE))
    tr_lb_abs = tr_s + TRAIN_INTRO_FRAMES
    tr_xf = int(round(TRAIN_XFADE_SEC * SAMPLE_RATE))
    tr_end_nom = tr_s + TRAIN_TOTAL_FRAMES
    shift_tr = refine_wrap_offset(train_c_full.mean(axis=1), tr_lb_abs, tr_end_nom, tr_xf, max_shift=int(0.015 * SAMPLE_RATE))
    # Keep exact TRAIN_TOTAL_FRAMES by shifting tr_s slightly (preserves exact QOA-20 alignment!)
    tr_lb_shifted = tr_lb_abs - shift_tr
    tr_s_adj = tr_lb_shifted - TRAIN_INTRO_FRAMES
    tr_e_adj = tr_s_adj + TRAIN_TOTAL_FRAMES
    print(f"   Train wrap micro-shift={shift_tr}f ({shift_tr/SAMPLE_RATE*1000:.2f}ms) slice=[{tr_s_adj}..{tr_e_adj}] intro={TRAIN_INTRO_FRAMES}f")

    def slice_train(buf: np.ndarray, fn: str) -> np.ndarray:
        seg = buf[tr_s_adj:tr_e_adj].copy()
        pre = buf[tr_lb_shifted - tr_xf : tr_lb_shifted].copy()
        seg = xfade_tail_to_pre(seg, pre)
        # Tiny 12ms fade-in at t=0 so first entry never clicks
        fi = int(0.012 * SAMPLE_RATE)
        seg[:fi] *= np.linspace(0.0, 1.0, fi, dtype=np.float32)[:, None]
        return master_gain_limit(seg, TARGET_RMS_DB[fn], ceil_db=-2.5)

    print("[2/4] Filtering & separating Corridor (Twilight Corridor) layers...")
    corr_c_full = apply_zero_phase_eq(
        corr_raw,
        lambda f: (
            butter2_hpf_gain(f, 28.0, 2)
            * low_shelf_gain(f, 115.0, -2.8)
            * peaking_bell_gain(f, 780.0, +2.4, 0.65)
            * butter2_lpf_gain(f, 12500.0, 2)
        ),
    )
    corr_e_full = apply_zero_phase_eq(
        corr_raw,
        lambda f: (
            butter2_hpf_gain(f, 28.0, 2)
            * low_shelf_gain(f, 110.0, -1.8)
            * peaking_bell_gain(f, 300.0, +1.2, 0.70)
            * high_shelf_gain(f, 450.0, -2.5)
            * butter2_lpf_gain(f, 680.0, 2)
        ),
    )
    corr_h = hpss_harmonic_blend(corr_raw, blend_harm=0.82, k_time=19, k_freq=15, power=1.8)
    corr_u_eq = apply_zero_phase_eq(
        corr_h,
        lambda f: (
            butter2_hpf_gain(f, 110.0, 2)
            * low_shelf_gain(f, 185.0, -6.5)
            * peaking_bell_gain(f, 950.0, +1.5, 0.70)
            * butter2_lpf_gain(f, 4000.0, 2)
        ),
    )
    corr_u_full = add_velvet_hall(corr_u_eq, wet=0.25, rt60=2.0, predelay_ms=24.0, seed=302)

    # Ethereal Init (Progress=0 Ancient room) cloud loop extracted from opening twilight passage
    ci_pad_a = max(0, int((CORRIDOR_INTRO_START_SEC - 4.0) * SAMPLE_RATE))
    ci_pad_b = min(len(corr_raw), int((CORRIDOR_INTRO_END_SEC + 4.0) * SAMPLE_RATE))
    ci_h = hpss_harmonic_blend(corr_raw[ci_pad_a:ci_pad_b], blend_harm=0.92, k_time=23, k_freq=15, power=2.0)
    ci_eq = apply_zero_phase_eq(
        ci_h,
        lambda f: (
            butter2_hpf_gain(f, 145.0, 4)
            * butter2_lpf_gain(f, 1250.0, 3)
        ),
    )
    ci_wet = add_velvet_hall(ci_eq, wet=0.32, rt60=2.3, predelay_ms=26.0, seed=303, lpf_hz=1400.0, hpf_hz=180.0)
    ci_a = int(round(CORRIDOR_INTRO_START_SEC * SAMPLE_RATE)) - ci_pad_a
    ci_xf = int(round(CORRIDOR_INTRO_XFADE_SEC * SAMPLE_RATE))
    ci_seg = ci_wet[ci_a : ci_a + CORRIDOR_INTRO_FRAMES].copy()
    # Use tail continuation from ci_a - ci_xf or cross-blend end into head using continuation pad
    ci_tail_src = ci_wet[ci_a + CORRIDOR_INTRO_FRAMES : ci_a + CORRIDOR_INTRO_FRAMES + ci_xf]
    if len(ci_tail_src) == ci_xf:
        u = np.linspace(0.0, 1.0, ci_xf, dtype=np.float32)[:, None]
        # Seamless wrap: blend head with continuation past loop end!
        ci_seg[:ci_xf] = ci_tail_src * np.cos(0.5 * np.pi * u) + ci_seg[:ci_xf] * np.sin(0.5 * np.pi * u)
    else:
        pre_ci = ci_wet[ci_a - ci_xf : ci_a]
        ci_seg = xfade_tail_to_pre(ci_seg, pre_ci)
    corr_intro = master_gain_limit(ci_seg, TARGET_RMS_DB["journey_corridor_intro.wav"], ceil_db=-8.0)

    # Slice Corridor with IDENTICAL seamless continuation overlap-add across all 3 layers!
    co_s = int(round(CORRIDOR_LOOP_START_SEC * SAMPLE_RATE))
    co_e = co_s + CORRIDOR_TOTAL_FRAMES
    co_xf = int(round(CORRIDOR_XFADE_SEC * SAMPLE_RATE))
    # Continuation window after co_e exists up to 212.40s (~4.6s available!)
    shift_co = refine_wrap_offset(corr_c_full.mean(axis=1), co_s + co_xf, co_e + co_xf, min(co_xf, int(0.4 * SAMPLE_RATE)), max_shift=int(0.020 * SAMPLE_RATE))
    co_s_adj = max(0, co_s - shift_co)
    co_e_adj = co_s_adj + CORRIDOR_TOTAL_FRAMES
    print(f"   Corridor wrap micro-shift={shift_co}f ({shift_co/SAMPLE_RATE*1000:.2f}ms) slice=[{co_s_adj}..{co_e_adj}]")

    def slice_corridor(buf: np.ndarray, fn: str) -> np.ndarray:
        seg = buf[co_s_adj:co_e_adj].copy()
        cont = buf[co_e_adj : co_e_adj + co_xf].copy()
        u = np.linspace(0.0, 1.0, co_xf, dtype=np.float32)[:, None]
        # Blend beginning of loop smoothly from natural continuation tail after co_e_adj -> zero jump at wrap!
        seg[:co_xf] = cont * np.cos(0.5 * np.pi * u) + seg[:co_xf] * np.sin(0.5 * np.pi * u)
        return master_gain_limit(seg, TARGET_RMS_DB[fn], ceil_db=-2.5)

    stems = {
        "journey_corridor_intro.wav":   corr_intro,
        "journey_train_combat.wav":     slice_train(train_c_full, "journey_train_combat.wav"),
        "journey_train_explore.wav":    slice_train(train_e_full, "journey_train_explore.wav"),
        "journey_train_unknown.wav":    slice_train(train_u_full, "journey_train_unknown.wav"),
        "journey_corridor_combat.wav":  slice_corridor(corr_c_full, "journey_corridor_combat.wav"),
        "journey_corridor_explore.wav": slice_corridor(corr_e_full, "journey_corridor_explore.wav"),
        "journey_corridor_unknown.wav": slice_corridor(corr_u_full, "journey_corridor_unknown.wav"),
    }

    print("[3/4] Writing 7 WAVs + Godot .wav.import files (compress/mode=2 QOA)...")
    metrics = []
    for fn, uid_prefix, exp_frames, lb in EXPECTED_STEMS:
        buf = stems[fn]
        assert len(buf) == exp_frames, f"{fn}: got {len(buf)} expected {exp_frames}"
        save_wav_i16(OUT_DIR / fn, buf)
        write_wav_import(fn, uid_prefix, lb)
        m = measure_stem(buf, lb, fn)
        metrics.append(m)
        print(
            f"   {fn:30s} | {m['frames']:7d}f ({m['dur_s']:6.2f}s) lb={lb:6d} | "
            f"rms={m['rms_db']:6.2f} pk={m['peak_db']:5.2f} cr={m['crest_db']:4.1f} dr={m['dr_db']:4.1f} | "
            f"cent={m['cent_hz']:5.1f} r85={m['r85_hz']:6.1f} sub={m['sub_pct']:4.1f}% bass={m['bass_pct']:4.1f}% mid={m['mid_pct']:4.1f}% air={m['air_pct']:.3f}% | "
            f"jump={m['wrap_jump']}"
        )

    MANIFEST_PATH.parent.mkdir(parents=True, exist_ok=True)
    MANIFEST_PATH.write_text(
        json.dumps({"signature": script_signature(), "stems": metrics}, indent=2, ensure_ascii=False),
        encoding="utf-8",
    )

    print("[4/4] Post outputs...")
    if render_audition_dir is not None:
        render_audition_reels(stems, render_audition_dir)
    if do_chart:
        render_chart(train_raw, corr_raw, stems, metrics, CHART_PATH)

    print(
        f"JOURNEY_MUSIC_READY count={len(EXPECTED_STEMS)} "
        f"train={TRAIN_TOTAL_FRAMES}f(intro={TRAIN_INTRO_FRAMES}f) "
        f"corridor={CORRIDOR_TOTAL_FRAMES}f intro={CORRIDOR_INTRO_FRAMES}f"
    )


def main() -> None:
    ap = argparse.ArgumentParser(description="Prepare Act 3 Journey dual-route vanilla-parity adaptive BGM stems.")
    ap.add_argument("--force", action="store_true", help="Force full DSP mastering from archived masters.")
    ap.add_argument("--render-audition", type=str, default="", help="Optional output directory for MP3 audition reels.")
    ap.add_argument("--render-chart", action="store_true", help="Render 6-panel verification PNG chart to docs/previews/.")
    args = ap.parse_args()

    ensure_masters()
    aud_dir = Path(args.render_audition) if args.render_audition else None
    if not args.force and aud_dir is None and not args.render_chart and verify_cached():
        print(
            f"JOURNEY_MUSIC_READY (cached) count={len(EXPECTED_STEMS)} "
            f"train={TRAIN_TOTAL_FRAMES}f(intro={TRAIN_INTRO_FRAMES}f) "
            f"corridor={CORRIDOR_TOTAL_FRAMES}f intro={CORRIDOR_INTRO_FRAMES}f"
        )
        return

    build_all(aud_dir, args.render_chart)


if __name__ == "__main__":
    main()
