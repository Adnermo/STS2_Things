#!/usr/bin/env python3
"""Prepare 8-form sample-accurate, beat- & melody-locked adaptive Boss BGM WAV stems
and Godot .wav.import files (QOA compress/mode=2) for Act 3 "Journey" Boss:
《想象之兽》(ThingsImaginationBeast / ThingsImaginationBeastBossEncounter).

Master sources (archived under source_assets/music/imagination_beast/masters/):
    01_starry_night_master.wav  <- The Starless March.wav      (golden unstretched reference, ~110.3 BPM, F#m)
    02_collage_master.wav       <- The Starless March (1).wav  (Victorian paper-theatre carnival)
    03_picasso_master.wav       <- The Starless March (2).wav  (Mediterranean cubist flamenco concerto)
    04_inkwash_master.wav       <- The Starless March (3).wav  (Song-dynasty Chinese ink-wash ensemble)
    05_aero_master.wav          <- The Starless March (4).wav  (2000s Frutiger Aero sea-glass electronic)
    06_maximalist_master.wav    <- The Starless March (5).wav  (Opulent baroque cathedral organ/harpsichord)
    07_ascii_master.wav         <- The Starless March (6).wav  (Retro orbital-mainframe chiptune/FM tracker)
    08_realism_master.wav       <- The Starless March (7).wav  (35mm storm-sea solo cello & foghorn)

DSP Pipeline (for each variant 02..08):
    1. Piece-wise chroma-ridge tracking against 01_starry_night on ~4-bar (~8.7s) downbeat landmarks.
    2. Fine 2.67ms stereo spectral-flux cross-correlation refining each anchor within +/-140ms (sub-10ms lock).
    3. Pre-padded studio time-warping via FFmpeg librubberband (pitch=1.0, phase=laminar, pitchq=quality,
       style-tailored transient/window mode) + 40ms equal-power overlap-add on segment seams.
    4. Gentle style-preserving zero-phase pure-NumPy mastering EQ (preserving each art style's character
       while smoothing harsh digital >13-15kHz edge and rounding low end to match vanilla STS2 warmth).
    5. Perceptual integrated loudness matching via FFmpeg ebur128 (LUFS-I parity across all 8 styles so
       mid-bar style morphs have zero startling volume jump; Realism intentionally -1.4 LU for stark intimacy).
    6. Exact sample-length parity: all 8 loop bodies share IDENTICAL frame count LOOP_FRAMES (aligned to
       QOA 20-sample slices); 01_starry_night carries unedited 9.033s Intro with hardware loop_begin.
    7. Separate 7.50s DefeatStinger (146.051..153.550s) whose monumental final F# chord slams at t=3.000s,
       syncing frame-accurately with NImaginationDeathController.DissolveStartSec = 3.00f!

Fast incremental mode (default for build.ps1):
    Verifies all 9 WAVs, .import files, exact loop frame parity, and master mtime/size manifest in <0.1s.
    Pass --force to run the full librubberband + ebur128 mastering pipeline.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import tempfile
import wave
from dataclasses import dataclass
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SAMPLE_RATE = 48_000
QOA_SLICE_SAMPLES = 20

MASTERS_DIR = ROOT / "source_assets" / "music" / "imagination_beast" / "masters"
OUT_DIR = ROOT / "music" / "imagination_beast"
MANIFEST_PATH = ROOT / "source_assets" / "music" / "imagination_beast" / "sync_manifest.json"
CHART_PATH = ROOT / "docs" / "previews" / "imagination-beast-8form-music-sync.png"

DOWNLOAD_FALLBACKS = {
    "01_starry_night": Path(r"D:\Download\The Starless March.wav"),
    "02_collage":      Path(r"D:\Download\The Starless March (1).wav"),
    "03_picasso":      Path(r"D:\Download\The Starless March (2).wav"),
    "04_inkwash":      Path(r"D:\Download\The Starless March (3).wav"),
    "05_aero":         Path(r"D:\Download\The Starless March (4).wav"),
    "06_maximalist":   Path(r"D:\Download\The Starless March (5).wav"),
    "07_ascii":        Path(r"D:\Download\The Starless March (6).wav"),
    "08_realism":      Path(r"D:\Download\The Starless March (7).wav"),
}

# Canonical golden timeline anchors on 01_starry_night_master.wav (~110.34 BPM, bar ≈ 2.175s)
T_INTRO_START = 0.060
T_LOOP_START = 9.093     # Bar 5: iconic French horn solo entry over swirling strings
T_LOOP_END = 144.667     # Bar 67: calm tonic F# resolve right after colossal climax (62 bars = 135.574s)
T_STINGER_START = 146.051 # Exactly 3.000s before monumental 149.051s final chord!
T_STINGER_END = 153.551   # 7.500s total including full 4.5s natural hall reverb decay

# Exact QOA-aligned canonical sample lengths
INTRO_FRAMES = int(round((T_LOOP_START - T_INTRO_START) * SAMPLE_RATE / QOA_SLICE_SAMPLES)) * QOA_SLICE_SAMPLES
LOOP_FRAMES = int(round((T_LOOP_END - T_LOOP_START) * SAMPLE_RATE / QOA_SLICE_SAMPLES)) * QOA_SLICE_SAMPLES
LOOP_DUR_SEC = LOOP_FRAMES / SAMPLE_RATE
INTRO_DUR_SEC = INTRO_FRAMES / SAMPLE_RATE

# Target perceptual loudness (integrated LUFS). Mod plays Boss WAVs at -4.5 dB authored gain.
# -19.2 LUFS aligns closely with our -19.8..-20.0 dBFS orchestral Boss tracks while balancing dry/bright styles.
TARGET_LUFS_DEFAULT = -19.2
TARGET_LUFS_REALISM = -20.6  # Slightly starker, intimate disenchantment contrast
PEAK_LIMIT_DB = -2.0


@dataclass(frozen=True)
class RidgePiece:
    """Continuous linear mapping piece: ref [ref_start..ref_end] -> var starting near ref + lag_start_est
    and ending near ref + lag_end_est (seconds relative to master WAV start)."""
    ref_start: float
    ref_end: float
    lag_start: float
    lag_end: float
    search_chroma_sec: float = 1.25
    search_flux_ms: float = 125.0
    splice_xfade_sec: float = 0.14


@dataclass(frozen=True)
class FormSpec:
    slug: str
    style_id: str
    cn_name: str
    out_filename: str
    uid_prefix: str
    color: str
    target_lufs: float
    rb_opts: str
    # EQ parameters: (hpf_hz, ls_freq, ls_db_total, hs_freq, hs_db_total, lpf_hz)
    eq: tuple[float, float, float, float, float, float]
    ridges: tuple[RidgePiece, ...]
    anchor_step_bars: int = 4


FORMS: tuple[FormSpec, ...] = (
    FormSpec(
        slug="01_starry_night",
        style_id="starry_night",
        cn_name="星夜之兽",
        out_filename="imagination_beast_boss_theme.wav",
        uid_prefix="ibsn",
        color="#4E88D4",
        target_lufs=TARGET_LUFS_DEFAULT,
        rb_opts="",
        eq=(24.0, 150.0, +1.2, 5200.0, -1.2, 14500.0),
        ridges=(),
    ),
    FormSpec(
        slug="02_collage",
        style_id="collage",
        cn_name="拼贴之兽",
        out_filename="imagination_beast_collage.wav",
        uid_prefix="ibcl",
        color="#C98A4B",
        target_lufs=TARGET_LUFS_DEFAULT,
        rb_opts="transients=crisp:detector=compound:phase=laminar:window=standard:smoothing=on:pitchq=quality",
        eq=(28.0, 145.0, +0.4, 5000.0, -1.6, 13800.0),
        ridges=(RidgePiece(T_LOOP_START, T_LOOP_END, -0.10, -1.45, search_chroma_sec=1.1, search_flux_ms=110.0),),
    ),
    FormSpec(
        slug="03_picasso",
        style_id="picasso",
        cn_name="立体之兽",
        out_filename="imagination_beast_picasso.wav",
        uid_prefix="ibpc",
        color="#E06D3B",
        target_lufs=TARGET_LUFS_DEFAULT,
        rb_opts="transients=crisp:detector=percussive:phase=laminar:window=short:smoothing=off:pitchq=quality",
        eq=(32.0, 140.0, -0.5, 4800.0, -2.6, 12800.0),
        ridges=(
            # Exact 100.9s continuous linear ridge (+26.0s flamenco guitar intro trimmed)
            RidgePiece(T_LOOP_START, 110.000, +26.05, +24.20, search_chroma_sec=1.3, search_flux_ms=120.0),
            # High-energy blazing climax mapped onto matched F#m/C# bars on the 110.000s downbeat
            RidgePiece(110.000, T_LOOP_END, -4.60, -5.60, search_chroma_sec=1.8, search_flux_ms=130.0, splice_xfade_sec=0.11),
        ),
    ),
    FormSpec(
        slug="04_inkwash",
        style_id="inkwash",
        cn_name="水墨之兽",
        out_filename="imagination_beast_inkwash.wav",
        uid_prefix="ibiw",
        color="#6E8F98",
        target_lufs=TARGET_LUFS_DEFAULT,
        rb_opts="transients=mixed:detector=compound:phase=laminar:window=standard:smoothing=on:pitchq=quality",
        eq=(26.0, 155.0, +1.6, 5200.0, -1.5, 13800.0),
        ridges=(
            # Ridge A: opening motif [9.09..44.59] -> var [2.1..37.4]
            RidgePiece(T_LOOP_START, 44.587, -6.95, -7.25, search_chroma_sec=1.1, search_flux_ms=120.0),
            # Skips exact ~4-bar extra meditative flute breath [37.4..45.7], locks Ridge B [44.59..144.67]
            RidgePiece(44.587, T_LOOP_END, +1.15, -0.05, search_chroma_sec=1.3, search_flux_ms=120.0, splice_xfade_sec=0.16),
        ),
    ),
    FormSpec(
        slug="05_aero",
        style_id="aero",
        cn_name="千禧之兽",
        out_filename="imagination_beast_aero.wav",
        uid_prefix="ibae",
        color="#2CB5E8",
        target_lufs=TARGET_LUFS_DEFAULT - 0.3,
        rb_opts="transients=crisp:detector=percussive:phase=laminar:window=standard:smoothing=off:pitchq=quality",
        eq=(28.0, 130.0, +0.0, 6200.0, -2.8, 14200.0),
        ridges=(RidgePiece(T_LOOP_START, T_LOOP_END, +8.00, +4.45, search_chroma_sec=1.1, search_flux_ms=110.0),),
    ),
    FormSpec(
        slug="06_maximalist",
        style_id="maximalist",
        cn_name="极繁之兽",
        out_filename="imagination_beast_maximalist.wav",
        uid_prefix="ibmx",
        color="#D4AF37",
        target_lufs=TARGET_LUFS_DEFAULT,
        rb_opts="transients=crisp:detector=compound:phase=laminar:window=standard:smoothing=on:pitchq=quality",
        eq=(24.0, 155.0, +2.8, 5200.0, -1.8, 13600.0),
        ridges=(RidgePiece(T_LOOP_START, T_LOOP_END, -0.15, -5.85, search_chroma_sec=1.1, search_flux_ms=110.0),),
    ),
    FormSpec(
        slug="07_ascii",
        style_id="ascii",
        cn_name="字符之兽",
        out_filename="imagination_beast_ascii.wav",
        uid_prefix="ibas",
        color="#36D399",
        target_lufs=TARGET_LUFS_DEFAULT - 0.5,
        rb_opts="transients=crisp:detector=percussive:phase=laminar:window=short:smoothing=off:pitchq=quality",
        eq=(28.0, 135.0, -0.4, 6500.0, -2.4, 15200.0),
        ridges=(RidgePiece(T_LOOP_START, T_LOOP_END, -0.20, -2.60, search_chroma_sec=1.1, search_flux_ms=105.0),),
    ),
    FormSpec(
        slug="08_realism",
        style_id="realism",
        cn_name="现实之兽",
        out_filename="imagination_beast_realism.wav",
        uid_prefix="ibrl",
        color="#94A3B8",
        target_lufs=TARGET_LUFS_REALISM,
        rb_opts="transients=smooth:detector=soft:phase=laminar:window=long:smoothing=on:pitchq=quality",
        eq=(34.0, 105.0, -1.6, 3800.0, +0.8, 12500.0),
        ridges=(
            # Opening raw lone cello + distant foghorn
            RidgePiece(T_LOOP_START, 61.500, -7.20, -5.00, search_chroma_sec=1.6, search_flux_ms=135.0),
            # Deep stormy mid cello progression
            RidgePiece(61.500, 110.000, +36.50, +35.00, search_chroma_sec=1.8, search_flux_ms=135.0, splice_xfade_sec=0.38),
            # Exact r=+0.56 matched soaring solo cello climax (var 63.2..97.9s)!
            RidgePiece(110.000, T_LOOP_END, -46.80, -46.80, search_chroma_sec=1.4, search_flux_ms=125.0, splice_xfade_sec=0.38),
        ),
        anchor_step_bars=6,
    ),
)

STINGER_FILENAME = "imagination_beast_defeat_stinger.wav"


def ensure_masters() -> None:
    MASTERS_DIR.mkdir(parents=True, exist_ok=True)
    for spec in FORMS:
        dst = MASTERS_DIR / f"{spec.slug}_master.wav"
        if not dst.is_file():
            fb = DOWNLOAD_FALLBACKS[spec.slug]
            if fb.is_file():
                shutil.copy2(fb, dst)
        if not dst.is_file():
            raise FileNotFoundError(f"Missing Imagination Beast master WAV: {dst}")


def compute_input_signature() -> dict:
    script_stat = Path(__file__).stat()
    masters = {}
    for spec in FORMS:
        p = MASTERS_DIR / f"{spec.slug}_master.wav"
        st = p.stat()
        masters[spec.slug] = {"size": st.st_size, "mtime_ns": st.st_mtime_ns}
    return {
        "version": 1,
        "script_size": script_stat.st_size,
        "script_sha1": hashlib.sha1(Path(__file__).read_bytes()).hexdigest()[:16],
        "intro_frames": INTRO_FRAMES,
        "loop_frames": LOOP_FRAMES,
        "masters": masters,
    }


def verify_existing_outputs_fast() -> bool:
    """Fast stdlib-only integrity check used by build.ps1 when inputs are unchanged."""
    if not MANIFEST_PATH.is_file():
        return False
    try:
        saved = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
        if saved.get("signature") != compute_input_signature():
            return False
    except Exception:
        return False

    expected_frames = {spec.out_filename: (INTRO_FRAMES + LOOP_FRAMES if spec.slug == "01_starry_night" else LOOP_FRAMES) for spec in FORMS}
    for fn, exp_f in expected_frames.items():
        wp = OUT_DIR / fn
        ip = wp.with_name(wp.name + ".import")
        if not wp.is_file() or not ip.is_file():
            return False
        with wave.open(str(wp), "rb") as w:
            if w.getnchannels() != 2 or w.getsampwidth() != 2 or w.getframerate() != SAMPLE_RATE or w.getnframes() != exp_f:
                return False
    sp = OUT_DIR / STINGER_FILENAME
    if not sp.is_file() or not sp.with_name(sp.name + ".import").is_file():
        return False
    return True


def load_pcm(path: Path) -> np.ndarray:
    with wave.open(str(path), "rb") as w:
        ch, sw, sr, nf = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
        if ch != 2 or sw != 2 or sr != SAMPLE_RATE:
            raise RuntimeError(f"Expected 48kHz stereo PCM16 WAV for {path}, got ch={ch}, sw={sw}, sr={sr}")
        raw = np.frombuffer(w.readframes(nf), dtype="<i2").reshape(-1, 2)
    return raw.astype(np.float64) / 32768.0


def write_wav_pcm16(path: Path, pcm: np.ndarray) -> np.ndarray:
    path.parent.mkdir(parents=True, exist_ok=True)
    pcm16 = np.round(np.clip(pcm, -1.0, 1.0) * 32767.0).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SAMPLE_RATE)
        w.writeframes(pcm16.tobytes())
    return pcm16


def write_wav_float32(path: Path, pcm: np.ndarray) -> None:
    """Write IEEE float32 stereo WAV via minimal RIFF header for lossless rubberband piping."""
    data = np.ascontiguousarray(pcm.astype("<f4")).tobytes()
    nbytes = len(data)
    header = (
        b"RIFF" + (36 + nbytes).to_bytes(4, "little") + b"WAVE"
        + b"fmt " + (16).to_bytes(4, "little")
        + (3).to_bytes(2, "little")  # WAVE_FORMAT_IEEE_FLOAT
        + (2).to_bytes(2, "little")
        + SAMPLE_RATE.to_bytes(4, "little")
        + (SAMPLE_RATE * 8).to_bytes(4, "little")
        + (8).to_bytes(2, "little")
        + (32).to_bytes(2, "little")
        + b"data" + nbytes.to_bytes(4, "little")
    )
    path.write_bytes(header + data)


def read_wav_float32_raw(raw_bytes: bytes) -> np.ndarray:
    arr = np.frombuffer(raw_bytes, dtype="<f4")
    n = (len(arr) // 2) * 2
    return arr[:n].reshape(-1, 2).astype(np.float64)


# ---- Pure-NumPy STFT, Chroma, Onset Flux & Zero-Phase EQ ----

def stft_mag_numpy(mono: np.ndarray, nfft: int, hop: int) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    n = len(mono)
    pad = nfft // 2
    x = np.pad(mono, (pad, pad), mode="reflect")
    n_frames = 1 + (len(x) - nfft) // hop
    stride = x.strides[0]
    frames = np.lib.stride_tricks.as_strided(x, shape=(n_frames, nfft), strides=(hop * stride, stride))
    win = np.hanning(nfft).astype(np.float64)
    # Chunked rfft to keep peak RAM modest
    out = np.empty((nfft // 2 + 1, n_frames), dtype=np.float64)
    bs = 1024
    for i in range(0, n_frames, bs):
        j = min(n_frames, i + bs)
        out[:, i:j] = np.abs(np.fft.rfft(frames[i:j] * win[None, :], axis=1)).T
    freqs = np.fft.rfftfreq(nfft, 1.0 / SAMPLE_RATE)
    times = np.arange(n_frames) * (hop / SAMPLE_RATE)
    return freqs, times, out


def compute_chroma(mono: np.ndarray, hop_s: float = 0.05) -> tuple[np.ndarray, np.ndarray]:
    hop = int(round(hop_s * SAMPLE_RATE))
    freqs, times, mag = stft_mag_numpy(mono, nfft=4096, hop=hop)
    valid = (freqs >= 65.0) & (freqs <= 2600.0)
    mv = mag[valid]
    midi = np.round(69.0 + 12.0 * np.log2(freqs[valid] / 440.0)).astype(int) % 12
    C = np.zeros((12, mv.shape[1]), dtype=np.float64)
    for k in range(12):
        mk = midi == k
        if np.any(mk):
            C[k] = np.sqrt((mv[mk] ** 2).sum(axis=0))
    # Smooth 3 frames (150ms) and mean-center for sharp chord discrimination
    kern = np.array([0.25, 0.5, 0.25])
    for k in range(12):
        C[k] = np.convolve(C[k], kern, mode="same")
    raw_norm = C / (np.linalg.norm(C, axis=0, keepdims=True) + 1e-12)
    centered = C - C.mean(axis=1, keepdims=True)
    centered /= np.linalg.norm(centered, axis=0, keepdims=True) + 1e-12
    return raw_norm, centered


def compute_onset_flux(mono: np.ndarray, hop: int = 128) -> np.ndarray:
    """High-resolution (2.67ms at hop=128) log-compressed spectral flux onset curve."""
    _, _, mag = stft_mag_numpy(mono, nfft=1024, hop=hop)
    lm = np.log1p(65.0 * mag)
    flux = np.maximum(0.0, np.diff(lm, axis=1)).sum(axis=0)
    # Light 3-frame Gaussian smoothing (~8ms FWHM) for crisp sub-10ms cross-correlation peak
    flux = np.convolve(flux, np.array([0.25, 0.5, 0.25]), mode="same")
    return flux


def biquad_shelf(freq: float, gain_db: float, slope: float = 0.70, kind: str = "low") -> np.ndarray:
    amp = 10.0 ** (gain_db / 40.0)
    w0 = 2.0 * np.pi * freq / SAMPLE_RATE
    cw, sw = np.cos(w0), np.sin(w0)
    alpha = sw / 2.0 * np.sqrt((amp + 1.0 / amp) * (1.0 / slope - 1.0) + 2.0)
    sq = 2.0 * np.sqrt(amp) * alpha
    if kind == "low":
        b0 = amp * ((amp + 1.0) - (amp - 1.0) * cw + sq)
        b1 = 2.0 * amp * ((amp - 1.0) - (amp + 1.0) * cw)
        b2 = amp * ((amp + 1.0) - (amp - 1.0) * cw - sq)
        a0 = (amp + 1.0) + (amp - 1.0) * cw + sq
        a1 = -2.0 * ((amp - 1.0) + (amp + 1.0) * cw)
        a2 = (amp + 1.0) + (amp - 1.0) * cw - sq
    else:
        b0 = amp * ((amp + 1.0) + (amp - 1.0) * cw + sq)
        b1 = -2.0 * amp * ((amp - 1.0) + (amp + 1.0) * cw)
        b2 = amp * ((amp + 1.0) + (amp - 1.0) * cw - sq)
        a0 = (amp + 1.0) - (amp - 1.0) * cw + sq
        a1 = 2.0 * ((amp - 1.0) - (amp + 1.0) * cw)
        a2 = (amp + 1.0) - (amp - 1.0) * cw - sq
    return np.array([[b0 / a0, b1 / a0, b2 / a0, 1.0, a1 / a0, a2 / a0]], dtype=np.float64)


def sos_zero_phase_mag_sq(freqs: np.ndarray, sos: np.ndarray) -> np.ndarray:
    w = 2.0 * np.pi * freqs / SAMPLE_RATE
    z1 = np.exp(-1j * w)
    z2 = z1 * z1
    ms = np.ones_like(freqs, dtype=np.float64)
    for b0, b1, b2, a0, a1, a2 in sos:
        num = b0 + b1 * z1 + b2 * z2
        den = a0 + a1 * z1 + a2 * z2
        ms *= (num.real ** 2 + num.imag ** 2) / np.maximum(den.real ** 2 + den.imag ** 2, 1e-24)
    return ms


def butter2_zero_phase_mag_sq(freqs: np.ndarray, cutoff_hz: float, kind: str) -> np.ndarray:
    wc = np.tan(np.pi * cutoff_hz / SAMPLE_RATE)
    wf = np.tan(np.minimum(freqs / SAMPLE_RATE, 0.499999) * np.pi)
    if kind == "low":
        h = 1.0 / (1.0 + (wf / max(wc, 1e-12)) ** 4)
        h[freqs >= SAMPLE_RATE * 0.5] = 0.0
        return h
    h = 1.0 / (1.0 + (wc / np.maximum(wf, 1e-12)) ** 4)
    h[freqs <= 0.0] = 0.0
    return h


def apply_style_eq(pcm: np.ndarray, eq: tuple[float, float, float, float, float, float]) -> np.ndarray:
    hpf_hz, ls_f, ls_db, hs_f, hs_db, lpf_hz = eq
    sig = pcm - np.mean(pcm, axis=0, keepdims=True)
    pad = min(16384, len(sig) - 1)
    padded = np.pad(sig, ((pad, pad), (0, 0)), mode="reflect")
    nfft = 1 << int(np.ceil(np.log2(len(padded))))
    freqs = np.fft.rfftfreq(nfft, 1.0 / SAMPLE_RATE)
    # Half dB in biquad because mag_sq squares amplitude (matches sosfiltfilt)
    sos = np.vstack([
        biquad_shelf(ls_f, ls_db * 0.5, 0.70, "low"),
        biquad_shelf(hs_f, hs_db * 0.5, 0.70, "high"),
    ])
    gain = (
        butter2_zero_phase_mag_sq(freqs, hpf_hz, "high")
        * sos_zero_phase_mag_sq(freqs, sos)
        * butter2_zero_phase_mag_sq(freqs, lpf_hz, "low")
    )[:, None]
    out = np.fft.irfft(np.fft.rfft(padded, n=nfft, axis=0) * gain, n=nfft, axis=0)
    return out[pad : pad + len(sig)]


def soft_limit(sig: np.ndarray, ceiling_db: float = PEAK_LIMIT_DB) -> np.ndarray:
    out = sig.copy()
    ceiling = 10.0 ** (ceiling_db / 20.0)
    peak = float(np.max(np.abs(out)))
    if peak > ceiling:
        thresh = ceiling * 0.85
        mag = np.abs(out)
        over = mag > thresh
        out[over] = np.sign(out[over]) * (
            thresh + (ceiling - thresh) * np.tanh((mag[over] - thresh) / (ceiling - thresh))
        )
    return out


def measure_lufs(pcm: np.ndarray, tmp_dir: Path) -> float:
    """Measure integrated EBU R128 LUFS via FFmpeg ebur128 filter."""
    tmp = tmp_dir / "lufs_probe.wav"
    write_wav_float32(tmp, pcm)
    proc = subprocess.run(
        ["ffmpeg", "-hide_banner", "-nostats", "-i", str(tmp), "-filter_complex", "ebur128=peak=true", "-f", "null", "-"],
        capture_output=True, text=True, check=True,
    )
    tmp.unlink(missing_ok=True)
    matches = re.findall(r"I:\s*([-+]?\d+(?:\.\d+)?)\s*LUFS", proc.stderr)
    if not matches:
        return 20.0 * np.log10(float(np.sqrt(np.mean(pcm ** 2))) + 1e-12)
    return float(matches[-1])


def eq_power_xfade(a_out: np.ndarray, b_in: np.ndarray) -> np.ndarray:
    n = len(a_out)
    t = np.linspace(0.0, 0.5 * np.pi, n, endpoint=False, dtype=np.float64)[:, None]
    return a_out * np.cos(t) + b_in * np.sin(t)


def best_waveform_shift(ref: np.ndarray, cand: np.ndarray, center: int, win: int, max_shift: int) -> int:
    r = ref.mean(axis=1)
    rn = float(np.linalg.norm(r))
    if rn < 1e-9:
        return center
    lo = max(0, center - max_shift)
    hi = min(len(cand) - win, center + max_shift)
    best_i, best_s = center, -1e18
    for off in range(lo, hi + 1, 2):
        seg = cand[off : off + win].mean(axis=1)
        sc = float(np.dot(r, seg)) / (rn * float(np.linalg.norm(seg)) + 1e-12)
        if sc > best_s:
            best_s, best_i = sc, off
    for off in range(max(lo, best_i - 2), min(hi, best_i + 2) + 1):
        seg = cand[off : off + win].mean(axis=1)
        sc = float(np.dot(r, seg)) / (rn * float(np.linalg.norm(seg)) + 1e-12)
        if sc > best_s:
            best_s, best_i = sc, off
    return best_i


# ---- Anchor Tracking & Piecewise librubberband Warping ----

def rubberband_stretch_padded(
    src_pcm: np.ndarray,
    v0_sec: float,
    v1_sec: float,
    target_frames: int,
    rb_opts: str,
    tmp_dir: Path,
    extra_head_frames: int = 0,
    extra_tail_frames: int = 0,
) -> np.ndarray:
    """Stretch src_pcm[v0..v1] to exact target_frames (plus extra_head/tail frames for OLA)
    using generous 0.45s vocoder warmup padding on both ends to eliminate boundary smear."""
    src_len = len(src_pcm)
    d_src = v1_sec - v0_sec
    d_ref = target_frames / SAMPLE_RATE
    tempo = d_src / max(d_ref, 1e-4)
    # Clamp safety guard against extreme artifacts
    tempo = float(np.clip(tempo, 0.88, 1.14))

    pad_ref_s = 0.45
    pad_src_s = pad_ref_s * tempo
    s_in0 = int(round((v0_sec - pad_src_s) * SAMPLE_RATE))
    s_in1 = int(round((v1_sec + pad_src_s) * SAMPLE_RATE))

    # Reflect/zero pad if very close to start or end of master WAV
    left_pad = max(0, -s_in0)
    right_pad = max(0, s_in1 - src_len)
    chunk = src_pcm[max(0, s_in0) : min(src_len, s_in1)]
    if left_pad > 0 or right_pad > 0:
        chunk = np.pad(chunk, ((left_pad, right_pad), (0, 0)), mode="edge")

    # Skip rubberband if tempo is already within 0.05% (bit-clean fast path)
    if abs(tempo - 1.0) < 0.0005:
        stretched = chunk
    else:
        in_wav = tmp_dir / "rb_in.wav"
        write_wav_float32(in_wav, chunk)
        filt = f"rubberband=tempo={tempo:.8f}:pitch=1.0:{rb_opts}"
        proc = subprocess.run(
            [
                "ffmpeg", "-y", "-loglevel", "error",
                "-i", str(in_wav),
                "-af", filt,
                "-f", "f32le", "-ac", "2", "-ar", str(SAMPLE_RATE),
                "pipe:1",
            ],
            capture_output=True, check=True,
        )
        in_wav.unlink(missing_ok=True)
        stretched = read_wav_float32_raw(proc.stdout)

    # Exact center crop using linear position corresponding to pad_src_s
    expected_total = len(chunk) / tempo
    scale_corr = len(stretched) / max(expected_total, 1.0)
    center_start = int(round(pad_ref_s * SAMPLE_RATE * scale_corr)) - extra_head_frames
    need = target_frames + extra_head_frames + extra_tail_frames
    c0 = max(0, center_start)
    out = stretched[c0 : c0 + need]
    if len(out) < need:
        out = np.pad(out, ((0, need - len(out)), (0, 0)), mode="edge")
    return out.copy()


def track_ridge_anchors(
    ridge: RidgePiece,
    step_bars: int,
    ref_chroma_c: np.ndarray,
    var_chroma_c: np.ndarray,
    ref_flux: np.ndarray,
    var_flux: np.ndarray,
    var_dur_sec: float,
) -> tuple[list[float], list[float], list[float]]:
    """Build exact monotone anchor pairs (R_k, V_k) across a continuous ridge using:
    1. Expected linear interpolation between ridge.lag_start and ridge.lag_end
    2. DP-smoothed chroma cross-correlation (+/- search_chroma_sec)
    3. High-resolution (2.67ms) onset spectral-flux micro-alignment (+/- search_flux_ms)
    """
    bar_s = 2.178
    span = ridge.ref_end - ridge.ref_start
    n_segs = max(2, int(round(span / (step_bars * bar_s))))
    R = np.linspace(ridge.ref_start, ridge.ref_end, n_segs + 1)

    hop_c = 0.05
    hop_f = 128.0 / SAMPLE_RATE
    half_c_win = int(round(3.5 / hop_c))  # 7.0s chroma context window
    half_f_win = int(round(2.0 / hop_f))  # 4.0s onset flux context window

    # Stage A: smooth chroma lag around linear prior
    lags_est = np.linspace(ridge.lag_start, ridge.lag_end, n_segs + 1)
    V_coarse = np.zeros_like(R)
    for k, (rk, lg0) in enumerate(zip(R, lags_est)):
        ri = int(round(rk / hop_c))
        r_lo = max(0, ri - half_c_win)
        r_hi = min(ref_chroma_c.shape[1], ri + half_c_win)
        wlen = r_hi - r_lo
        r_seg = ref_chroma_c[:, r_lo:r_hi]

        max_dl = int(round(ridge.search_chroma_sec / hop_c))
        best_lg = lg0
        best_sc = -1e9
        for dl in range(-max_dl, max_dl + 1):
            lg = lg0 + dl * hop_c
            v_lo = int(round((r_lo * hop_c + lg) / hop_c))
            if v_lo < 0 or v_lo + wlen > var_chroma_c.shape[1]:
                continue
            sc = float((r_seg * var_chroma_c[:, v_lo : v_lo + wlen]).sum(axis=0).mean())
            # Mild quadratic prior pulling toward expected linear line if chord is static
            sc -= 0.035 * ((dl * hop_c) ** 2)
            if sc > best_sc:
                best_sc = sc
                best_lg = lg
        V_coarse[k] = np.clip(rk + best_lg, 0.02, var_dur_sec - 0.02)

    # Fit robust smooth lag trend (3-point weighted median/mean) to prevent isolated chroma jitter
    raw_lags = V_coarse - R
    smooth_lags = raw_lags.copy()
    for _ in range(2):
        tmp_l = smooth_lags.copy()
        for k in range(1, len(tmp_l) - 1):
            tmp_l[k] = 0.25 * smooth_lags[k - 1] + 0.50 * smooth_lags[k] + 0.25 * smooth_lags[k + 1]
        smooth_lags = tmp_l
    V_mid = R + smooth_lags

    # Stage B: sub-10ms onset spectral-flux refinement
    V_fine = V_mid.copy()
    flux_corr_peaks = []
    max_df = int(round((ridge.search_flux_ms / 1000.0) / hop_f))
    for k, (rk, vk) in enumerate(zip(R, V_mid)):
        ri = int(round(rk / hop_f))
        r_lo = max(0, ri - half_f_win)
        r_hi = min(len(ref_flux), ri + half_f_win)
        rf = ref_flux[r_lo:r_hi]
        rf_n = rf - rf.mean()
        r_norm = float(np.linalg.norm(rf_n))
        if r_norm < 1e-8:
            flux_corr_peaks.append(0.0)
            continue

        vi_base = int(round((r_lo * hop_f + (vk - rk)) / hop_f))
        best_df = 0
        best_r = -1e9
        wlen = len(rf_n)
        for df in range(-max_df, max_df + 1):
            v_lo = vi_base + df
            if v_lo < 0 or v_lo + wlen > len(var_flux):
                continue
            vf = var_flux[v_lo : v_lo + wlen]
            vf_n = vf - vf.mean()
            denom = r_norm * (float(np.linalg.norm(vf_n)) + 1e-12)
            corr = float(np.dot(rf_n, vf_n)) / denom
            # Tiny zero-shift preference so flat regions don't drift
            corr_p = corr - 0.015 * ((df / max(max_df, 1)) ** 2)
            if corr_p > best_r:
                best_r = corr_p
                best_df = df
        # Only accept onset refinement when correlation is genuinely strong (> 0.14)
        if best_r > 0.14:
            V_fine[k] = np.clip(vk + best_df * hop_f, 0.02, var_dur_sec - 0.02)
        flux_corr_peaks.append(max(0.0, best_r))

    # Enforce healthy local tempo ratio [0.92, 1.08] for guaranteed artifact-free rubberband stretching
    for k in range(len(R) - 1):
        dr = R[k + 1] - R[k]
        dv = V_fine[k + 1] - V_fine[k]
        ratio = dv / dr
        if ratio < 0.92 or ratio > 1.08:
            V_fine[k + 1] = np.clip(V_fine[k] + dr * np.clip(ratio, 0.92, 1.08), 0.02, var_dur_sec - 0.02)

    return R.tolist(), V_fine.tolist(), flux_corr_peaks


def warp_variant_to_master(
    spec: FormSpec,
    var_pcm: np.ndarray,
    ref_chroma_c: np.ndarray,
    ref_flux: np.ndarray,
    tmp_dir: Path,
) -> tuple[np.ndarray, dict]:
    var_mono = var_pcm.mean(axis=1)
    var_dur = len(var_pcm) / SAMPLE_RATE
    _, var_chroma_c = compute_chroma(var_mono, hop_s=0.05)
    var_flux = compute_onset_flux(var_mono, hop=128)

    out = np.zeros((LOOP_FRAMES, 2), dtype=np.float64)
    ola_frames = int(round(0.040 * SAMPLE_RATE))  # 40ms equal-power pre-downbeat OLA inside a ridge
    all_R: list[float] = []
    all_V: list[float] = []
    ratios: list[float] = []
    ridge_splices: list[float] = []
    wrap_xf = int(round(0.110 * SAMPLE_RATE))
    first_pre_seg: np.ndarray | None = None

    for r_idx, ridge in enumerate(spec.ridges):
        R, V, fpeaks = track_ridge_anchors(
            ridge, spec.anchor_step_bars,
            ref_chroma_c, var_chroma_c, ref_flux, var_flux, var_dur,
        )
        all_R.extend(R)
        all_V.extend(V)

        for k in range(len(R) - 1):
            t0, t1 = R[k], R[k + 1]
            v0, v1 = V[k], V[k + 1]
            p0 = int(round((t0 - T_LOOP_START) * SAMPLE_RATE))
            p1 = LOOP_FRAMES if (r_idx == len(spec.ridges) - 1 and k == len(R) - 2) else int(round((t1 - T_LOOP_START) * SAMPLE_RATE))
            p0 = max(0, min(LOOP_FRAMES, p0))
            p1 = max(p0 + 1, min(LOOP_FRAMES, p1))
            seg_len = p1 - p0
            ratios.append((v1 - v0) / max(t1 - t0, 1e-4))

            is_very_first = (r_idx == 0 and k == 0)
            is_ridge_splice = (r_idx > 0 and k == 0)
            xf = wrap_xf if is_very_first else (int(round(ridge.splice_xfade_sec * SAMPLE_RATE)) if is_ridge_splice else (ola_frames if p0 > 0 else 0))
            xf = min(xf, seg_len // 3) if is_very_first else min(xf, p0, seg_len // 3)
            seg = rubberband_stretch_padded(
                var_pcm, v0, v1, seg_len, spec.rb_opts, tmp_dir,
                extra_head_frames=xf, extra_tail_frames=0,
            )
            if is_very_first:
                # Phase-continuous sample-exact lead-in directly preceding out[0] from the SAME vocoder pass!
                first_pre_seg = seg[:xf].copy()
            elif xf > 0:
                out[p0 - xf : p0] = eq_power_xfade(out[p0 - xf : p0], seg[:xf])
                if is_ridge_splice:
                    ridge_splices.append(t0 - T_LOOP_START)
            out[p0:p1] = seg[xf : xf + seg_len]

    # Seamless loop wrap using phase-exact lead-in preceding out[0] (near-zero sample jump!)
    if first_pre_seg is not None and len(first_pre_seg) > 0:
        w = len(first_pre_seg)
        out[-w:] = eq_power_xfade(out[-w:], first_pre_seg)

    # Cancel any small constant librubberband lookahead latency (+/-48ms) via global circular onset shift
    if spec.style_id != "realism":
        wf = compute_onset_flux(out.mean(axis=1), hop=128)
        s0_f = int(round(T_LOOP_START * SAMPLE_RATE / 128.0))
        rf_loop = ref_flux[s0_f : s0_f + len(wf)]
        n_cmp = min(len(rf_loop), len(wf))
        a = rf_loop[:n_cmp] - rf_loop[:n_cmp].mean()
        b = wf[:n_cmp] - wf[:n_cmp].mean()
        an = float(np.linalg.norm(a))
        bn = float(np.linalg.norm(b))
        if an > 1e-8 and bn > 1e-8:
            max_lg = int(round(0.048 * SAMPLE_RATE / 128.0))
            best_lg, best_c = 0, -1e9
            for lg in range(-max_lg, max_lg + 1):
                c = float(np.dot(a, np.roll(b, -lg))) / (an * bn)
                if c > best_c:
                    best_c, best_lg = c, lg
            if best_c > 0.12 and best_lg != 0:
                out = np.roll(out, -best_lg * 128, axis=0)
                # Keep sample continuity strictly exact across roll boundary (already circular!)

    info = {
        "anchors_R": all_R,
        "anchors_V": all_V,
        "ratio_min": float(min(ratios)),
        "ratio_max": float(max(ratios)),
        "ratio_mean": float(np.mean(ratios)),
        "ridge_splices_loop_sec": ridge_splices,
    }
    return out, info


def measure_sync_accuracy(ref_loop: np.ndarray, var_loop: np.ndarray) -> dict[str, float]:
    """Post-warp verification: measure residual beat offset (ms) & aligned chroma cosine similarity."""
    rm = ref_loop.mean(axis=1)
    vm = var_loop.mean(axis=1)
    rc_raw, rc_c = compute_chroma(rm, hop_s=0.10)
    vc_raw, vc_c = compute_chroma(vm, hop_s=0.10)
    n = min(rc_raw.shape[1], vc_raw.shape[1])
    cos_sim = float(np.mean((rc_raw[:, :n] * vc_raw[:, :n]).sum(axis=0)))
    cent_r = float(np.mean((rc_c[:, :n] * vc_c[:, :n]).sum(axis=0)))

    # Residual onset lag in 8-second chunks across the full loop (hop=128 = 2.67ms)
    rf = compute_onset_flux(rm, hop=128)
    vf = compute_onset_flux(vm, hop=128)
    hop_ms = 128.0 / SAMPLE_RATE * 1000.0
    win = int(round(8.0 * SAMPLE_RATE / 128.0))
    max_lag = int(round(60.0 / hop_ms))  # +/- 60ms window
    lags_ms = []
    for i in range(0, min(len(rf), len(vf)) - win, win):
        a = rf[i : i + win] - rf[i : i + win].mean()
        an = float(np.linalg.norm(a))
        if an < 1e-8:
            continue
        best_l, best_c = 0, -1e9
        for lg in range(-max_lag, max_lag + 1):
            j = i + lg
            if j < 0 or j + win > len(vf):
                continue
            b = vf[j : j + win] - vf[j : j + win].mean()
            c = float(np.dot(a, b)) / (an * float(np.linalg.norm(b)) + 1e-12)
            if c > best_c:
                best_c, best_l = c, lg
        if best_c > 0.15:
            lags_ms.append(abs(best_l * hop_ms))
    med_ms = float(np.median(lags_ms)) if lags_ms else 0.0
    p90_ms = float(np.percentile(lags_ms, 90)) if lags_ms else 0.0
    return {"cos_sim": cos_sim, "cent_r": cent_r, "med_err_ms": med_ms, "p90_err_ms": p90_ms}


def write_godot_wav(
    out_path: Path,
    pcm_float: np.ndarray,
    uid_prefix: str,
    loop: bool,
    loop_begin: int = 0,
    loop_end: int = -1,
) -> list[int]:
    pcm16 = write_wav_pcm16(out_path, pcm_float)
    rel_res = "res://" + out_path.relative_to(ROOT).as_posix()
    md5_hex = hashlib.md5(rel_res.encode("utf-8")).hexdigest()
    uid_seed = hashlib.sha1(rel_res.encode("utf-8")).hexdigest()[:10]
    sample_dest = f"res://.godot/imported/{out_path.name}-{md5_hex}.sample"
    loop_mode = 2 if loop else 0
    import_text = f"""[remap]

importer="wav"
type="AudioStreamWAV"
uid="uid://{uid_prefix}{uid_seed}"
path="{sample_dest}"

[deps]

source_file="{rel_res}"
dest_files=["{sample_dest}"]

[params]

force/8_bit=false
force/mono=false
force/max_rate=false
force/max_rate_hz=44100
edit/trim=false
edit/normalize=false
edit/loop_mode={loop_mode}
edit/loop_begin={loop_begin}
edit/loop_end={loop_end}
compress/mode=2
"""
    out_path.with_name(out_path.name + ".import").write_text(
        import_text, encoding="utf-8", newline="\n"
    )
    cmp_start = loop_begin if (loop and 0 <= loop_begin < len(pcm16)) else 0
    return np.abs(pcm16[cmp_start].astype(np.int32) - pcm16[-1].astype(np.int32)).tolist()


def export_mp3(pcm: np.ndarray, out_mp3: Path, tmp_dir: Path) -> None:
    tw = tmp_dir / "aud.wav"
    write_wav_pcm16(tw, pcm)
    subprocess.run(
        ["ffmpeg", "-y", "-loglevel", "error", "-i", str(tw), "-codec:a", "libmp3lame", "-b:a", "192k", str(out_mp3)],
        check=True,
    )
    tw.unlink(missing_ok=True)


def render_audition_reels(
    aud_dir: Path,
    loops: dict[str, np.ndarray],
    starry_full: np.ndarray,
    stinger: np.ndarray,
    tmp_dir: Path,
) -> None:
    aud_dir.mkdir(parents=True, exist_ok=True)
    # Reel 1: Continuous SAME-TIMESTAMP cross-style boss battle morph across ALL 8 FORMS!
    # Part A (0..56s of loop): switch every ~7.0s through all 8 forms (0.42s radial-wave equal-power crossfade)
    order = [s.style_id for s in FORMS] + ["starry_night"]
    xf = int(round(0.42 * SAMPLE_RATE))

    def stitch_morph_tour(t_start_s: float, step_s: float, seq: list[str]) -> np.ndarray:
        chunks = []
        cur = int(round(t_start_s * SAMPLE_RATE))
        step_n = int(round(step_s * SAMPLE_RATE))
        for i, sid in enumerate(seq):
            buf = loops[sid]
            end = min(LOOP_FRAMES, cur + step_n)
            seg = buf[cur:end].copy()
            if i > 0 and len(chunks) > 0 and len(seg) > xf:
                prev = chunks[-1]
                # Exact same-timestamp overlap: replace tail xf of prev with equal-power blend!
                prev_tail = prev[-xf:].copy()
                cur_lead = buf[cur - xf : cur].copy() if cur >= xf else seg[:xf].copy()
                chunks[-1] = np.vstack([prev[:-xf], eq_power_xfade(prev_tail, cur_lead)])
            chunks.append(seg)
            cur = end
            if cur >= LOOP_FRAMES:
                break
        return np.vstack(chunks)

    # Opening motif tour (starts at loop t=4.0s -> switches every 6.5s across all 8 styles!)
    tour_a = stitch_morph_tour(4.0, 6.5, order)
    # Climax rapid tour (starts at loop t=101.0s [master ~110s climax!] -> switches every 4.2s across all 8!)
    tour_b = stitch_morph_tour(100.5, 4.2, ["starry_night", "maximalist", "ascii", "inkwash", "aero", "picasso", "collage", "realism"])
    # Subtle beep separator
    tn = np.arange(int(0.08 * SAMPLE_RATE)) / SAMPLE_RATE
    bp = np.repeat((0.06 * np.sin(np.pi * tn / 0.08) ** 2 * np.sin(2 * np.pi * 880 * tn))[:, None], 2, axis=1)
    gap = np.zeros((int(0.35 * SAMPLE_RATE), 2))
    sep = np.vstack([gap, bp, gap])

    export_mp3(tour_a, aud_dir / "reel1_opening_8form_morph.mp3", tmp_dir)
    export_mp3(tour_b, aud_dir / "reel2_climax_8form_morph.mp3", tmp_dir)

    # Reel 3: Loop wraps (starry, collage, inkwash, ascii, aero, maximalist, picasso, realism) + key internal splices + stinger
    wrap_parts = [
        starry_full[INTRO_FRAMES - int(3.0 * SAMPLE_RATE) : INTRO_FRAMES + int(3.0 * SAMPLE_RATE)],  # Intro -> Loop
    ]
    for s in FORMS:
        lp = loops[s.style_id]
        wrap_parts.append(np.vstack([lp[-int(2.8 * SAMPLE_RATE):], lp[:int(2.8 * SAMPLE_RATE)]]))
    # Key ridge splices: inkwash @ 35.5s (master 44.6s), picasso @ 100.9s (master 110s), realism @ 100.9s
    for sid, sp_s in [("inkwash", 44.587 - T_LOOP_START), ("picasso", 110.000 - T_LOOP_START), ("realism", 110.000 - T_LOOP_START)]:
        c = int(round(sp_s * SAMPLE_RATE))
        wrap_parts.append(loops[sid][c - int(2.6 * SAMPLE_RATE) : c + int(2.6 * SAMPLE_RATE)])
    wrap_parts.append(stinger)

    reel3 = wrap_parts[0]
    for p in wrap_parts[1:]:
        reel3 = np.vstack([reel3, sep, p])
    export_mp3(reel3, aud_dir / "reel3_wraps_splices_stinger.mp3", tmp_dir)


def render_chart(
    report_rows: list[dict],
    warp_infos: dict[str, dict],
    ref_loop: np.ndarray,
    out_path: Path,
) -> None:
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    from matplotlib.patches import FancyBboxPatch

    plt.rcParams["font.sans-serif"] = ["Microsoft YaHei", "SimHei", "DejaVu Sans"]
    plt.rcParams["axes.unicode_minus"] = False

    bg_fig = "#0B0F17"
    bg_ax = "#121824"
    fg = "#E6EDF3"
    sub = "#94A3B8"

    fig = plt.figure(figsize=(16.0, 10.2), dpi=140, facecolor=bg_fig)
    gs = fig.add_gridspec(3, 2, height_ratios=[1.22, 1.05, 0.98], width_ratios=[1.22, 1.0],
                          hspace=0.40, wspace=0.22, left=0.055, right=0.97, top=0.88, bottom=0.065)

    fig.suptitle(
        "《想象之兽》8 态同相位锁拍自适应 Boss BGM 架构与母带验收  |  The Starless March (~110.3 BPM, F# Minor)",
        color=fg, fontsize=14.5, fontweight="bold", y=0.962,
    )
    fig.text(
        0.5, 0.927,
        f"全 8 轨严格等长 {LOOP_FRAMES:,} 采样（{LOOP_DUR_SEC:.3f}s · 62 小节） · FFmpeg librubberband 分段锁相 · EBU R128 感知响度拉齐 · QOA 压缩",
        ha="center", color=sub, fontsize=10.0,
    )

    # Panel 1 (top left): Reference vs 7 variants raw lag curves corrected by librubberband
    ax1 = fig.add_subplot(gs[0, 0], facecolor=bg_ax)
    ax1.axhline(0.0, color="#4E88D4", lw=1.6, ls="--", label="01 星夜之兽（基准 0 拉伸）")
    for spec in FORMS[1:]:
        wi = warp_infos[spec.style_id]
        rs = np.array(wi["anchors_R"]) - T_LOOP_START
        lags = np.array(wi["anchors_V"]) - np.array(wi["anchors_R"])
        # Split on ridge jumps > 4s so lines don't connect across trimmed bars
        jump_idx = np.where(np.abs(np.diff(lags)) > 4.0)[0]
        parts = np.split(np.arange(len(rs)), jump_idx + 1)
        for pi, seg in enumerate(parts):
            ax1.plot(rs[seg], lags[seg], color=spec.color, lw=1.8, marker="o", ms=2.6,
                     label=f"{spec.slug[:2]} {spec.cn_name}" if pi == 0 else None)
    ax1.set_xlim(0, LOOP_DUR_SEC)
    ax1.set_xlabel("统一循环时间轴 (秒)", color=sub, fontsize=9)
    ax1.set_ylabel("校正前母带偏移 var − ref (秒)", color=fg, fontsize=9.2)
    ax1.set_title("1. 分段色度 + 2.67ms 瞬态锚点追踪（已规整至统一时间轴）", color=fg, fontsize=10.8, loc="left", pad=6)
    ax1.legend(loc="lower left", ncol=2, fontsize=7.6, facecolor=bg_fig, edgecolor="#273244", labelcolor=fg)
    ax1.tick_params(colors=sub, labelsize=8.3)
    ax1.grid(True, color="#243044", ls=":", lw=0.7)
    for sp in ax1.spines.values():
        sp.set_color("#273244")

    # Panel 2 (top right): Post-warp chroma similarity & median onset residual error (ms)
    ax2 = fig.add_subplot(gs[0, 1], facecolor=bg_ax)
    var_rows = [r for r in report_rows if r["style_id"] not in ("starry_night", "defeat_stinger")]
    x = np.arange(len(var_rows))
    cols = [r["color"] for r in var_rows]
    sims = [r["cos_sim"] * 100.0 for r in var_rows]
    errs = [r["med_err_ms"] for r in var_rows]
    ax2.bar(x - 0.18, sims, width=0.35, color=cols, alpha=0.90, edgecolor=fg, lw=0.6, label="对齐后色度相似度 (%)")
    ax2.set_ylim(0, 122)
    ax2.set_ylabel("色度余弦相似度 (%)", color=fg, fontsize=9.0)
    ax2b = ax2.twinx()
    ax2b.bar(x + 0.18, errs, width=0.35, color="#FDE047", alpha=0.82, edgecolor="#1E293B", lw=0.6, label="中位节拍残差 (ms)")
    ax2b.axhline(15.0, color="#34D399", ls="--", lw=0.9, alpha=0.75)
    ax2b.set_ylim(0, 52)
    ax2b.set_ylabel("中位瞬态残差 (ms)", color="#FDE047", fontsize=9.0)
    ax2b.tick_params(axis="y", colors="#FDE047", labelsize=8.2)
    for i, (sm, er) in enumerate(zip(sims, errs)):
        ax2.text(i - 0.18, sm + 1.8, f"{sm:.0f}%", color=fg, fontsize=7.2, ha="center")
        ax2b.text(i + 0.18, er + 1.0, f"{er:.1f}", color="#FEF08A", fontsize=7.0, ha="center")
    ax2.set_xticks(x)
    ax2.set_xticklabels([r["cn_name"].replace("之兽", "") for r in var_rows], fontsize=8.5, color=fg)
    ax2.set_title("2. 规整后锁相精度（和声一致度 vs 节拍残差 ms）", color=fg, fontsize=10.8, loc="left", pad=6)
    h1, l1 = ax2.get_legend_handles_labels()
    h2, l2 = ax2b.get_legend_handles_labels()
    ax2.legend(h1 + h2, l1 + l2, loc="upper center", ncol=2, fontsize=7.5, facecolor=bg_fig, edgecolor="#273244", labelcolor=fg)
    ax2.tick_params(axis="x", colors=fg, labelsize=8.4)
    ax2.tick_params(axis="y", colors=sub, labelsize=8.2)
    ax2.grid(axis="y", color="#243044", ls=":", lw=0.7)
    for sp in ax2.spines.values():
        sp.set_color("#273244")
    for sp in ax2b.spines.values():
        sp.set_color("#273244")

    # Panel 3 (mid full width): 8-track parallel timeline diagram over Starry Night RMS envelope
    ax3 = fig.add_subplot(gs[1, :], facecolor=bg_ax)
    rm = ref_loop.mean(axis=1)
    hop = int(0.15 * SAMPLE_RATE)
    pts = (len(rm) - hop) // hop
    tt = np.arange(pts) * 0.15
    env = np.array([20.0 * np.log10(np.sqrt(np.mean(rm[i * hop : (i + 1) * hop] ** 2)) + 1e-12) for i in range(pts)])
    env_n = np.clip((env + 34.0) / 22.0, 0.0, 1.0)
    for idx_f, spec in enumerate(FORMS):
        y_base = 7 - idx_f
        ax3.fill_between(tt, y_base + 0.12, y_base + 0.12 + 0.66 * env_n, color=spec.color, alpha=0.55)
        ax3.plot([0, LOOP_DUR_SEC], [y_base + 0.12, y_base + 0.12], color=spec.color, lw=0.7, alpha=0.8)
        ax3.text(-1.2, y_base + 0.44, f"{spec.slug[:2]} {spec.cn_name}", color=fg, fontsize=8.3, ha="right", va="center")
        if spec.style_id in warp_infos:
            for sp_t in warp_infos[spec.style_id]["ridge_splices_loop_sec"]:
                ax3.plot([sp_t, sp_t], [y_base + 0.10, y_base + 0.84], color="#FDE047", lw=1.4, ls="-")
    for bx, lbl in [(0.0, "Loop起点\n(9.09s 圆号)"), (35.49, "B段起势\n(44.59s)"), (100.91, "C段大高潮\n(110.00s)"), (135.57, "回绕点\n(144.67s)")]:
        ax3.axvline(bx, color="#FFFFFF", alpha=0.45, lw=0.95, ls="--")
        ax3.text(bx, 8.08, lbl, color="#CBD5E1", fontsize=7.6, ha="center", va="bottom")
    ax3.set_xlim(-14.5, LOOP_DUR_SEC + 2.5)
    ax3.set_ylim(0, 8.65)
    ax3.set_yticks([])
    ax3.set_xlabel("统一循环时间轴 (秒) — 任意时刻切换画风直接跳转相同采样位置 t（黄线为去冗余小节接缝，已等功率淡接）", color=sub, fontsize=8.8)
    ax3.set_title("3. 8 态垂直等长同相位并行音轨总览（运行时仅常驻 ≤ 2 路 QOA 流，低内存零卡顿）", color=fg, fontsize=10.8, loc="left", pad=12)
    ax3.tick_params(axis="x", colors=sub, labelsize=8.3)
    for sp in ax3.spines.values():
        sp.set_color("#273244")

    # Panel 4 (bottom left): Perceptual LUFS-I & True Peak parity across all 9 stems
    ax4 = fig.add_subplot(gs[2, 0], facecolor=bg_ax)
    xp = np.arange(len(report_rows))
    lufs_vals = [r["lufs"] for r in report_rows]
    pk_vals = [r["peak_db"] for r in report_rows]
    bar_cols = [r["color"] for r in report_rows]
    ax4.bar(xp, [v + 32.0 for v in lufs_vals], bottom=-32.0, width=0.58, color=bar_cols, alpha=0.88, edgecolor=fg, lw=0.65)
    ax4.scatter(xp, pk_vals, color="#FDE047", s=32, zorder=5, label="峰值 Peak (dBFS)")
    ax4.axhline(TARGET_LUFS_DEFAULT, color="#34D399", ls="--", lw=1.0, zorder=2, label=f"统一响度目标 ({TARGET_LUFS_DEFAULT:.1f} LUFS)")
    for i, r in enumerate(report_rows):
        ax4.text(i, r["lufs"] + 0.65, f"{r['lufs']:.1f}\nLUFS", color=fg, fontsize=7.0, ha="center", va="bottom", zorder=7,
                 bbox=dict(boxstyle="round,pad=0.14", facecolor=bg_fig, edgecolor="#273244", alpha=0.92, lw=0.5))
    ax4.set_xticks(xp)
    ax4.set_xticklabels([r["cn_name"].replace("之兽", "") for r in report_rows], fontsize=8.0, color=fg)
    ax4.set_ylim(-31.0, 0.5)
    ax4.set_ylabel("电平 (LUFS / dBFS)", color=fg, fontsize=9.0)
    ax4.set_title("4. EBU R128 感知响度拉齐（游戏内叠加 -4.5 dB 播放，现实态 -1.4 LU 留白）", color=fg, fontsize=10.6, loc="left", pad=6)
    ax4.legend(loc="upper right", fontsize=7.4, facecolor=bg_fig, edgecolor="#273244", labelcolor=fg)
    ax4.tick_params(colors=sub, labelsize=8.1)
    ax4.grid(axis="y", color="#243044", ls=":", lw=0.7)
    for sp in ax4.spines.values():
        sp.set_color("#273244")

    # Panel 5 (bottom right): Runtime T1-T3 painting filter + morph + death timeline schematic
    ax5 = fig.add_subplot(gs[2, 1], facecolor=bg_ax)
    ax5.set_xlim(0, 10)
    ax5.set_ylim(0, 5.2)
    ax5.axis("off")
    ax5.set_title("5. 运行时动态编排（星夜涂绘开闸 → 8 态同相切换 → 死亡终章）", color=fg, fontsize=10.6, loc="left", pad=6)

    boxes = [
        (0.25, 3.30, 2.85, 1.35, "#4E88D4", "T1–T3 星夜渐进涂绘\n0%→33%→66%→100%\nLPF 1150→2200→4800→20k"),
        (3.55, 3.30, 2.90, 1.35, "#2CB5E8", "7 态径向波纹同相切轨\n1.35s 空间波纹同步\n0.59s 等功率同秒淡接"),
        (6.90, 3.30, 2.85, 1.35, "#94A3B8", "现实态 6 叶光学快门\n≤50% HP 祛魅截断\n0.24s 锐利快门瞬切"),
        (0.85, 0.72, 3.85, 1.35, "#D4AF37", "独立总线 ThingsImaginationBgm\n12dB LPF · 后台预载下一形态\n≤ 2 路 QOA 流常驻内存"),
        (5.30, 0.72, 3.85, 1.35, "#E06D3B", "死亡倒叙 DefeatStinger (7.5s)\nt=3.00s 重击对准破晓消融\n快速模式自动跳 1.09s 同步"),
    ]
    for x0, y0, w, h, col, txt in boxes:
        ax5.add_patch(FancyBboxPatch((x0, y0), w, h, boxstyle="round,pad=0.12,rounding_size=0.18",
                                     facecolor="#1A2233", edgecolor=col, lw=1.7, zorder=3))
        ax5.text(x0 + w * 0.5, y0 + h * 0.5, txt, color=fg, fontsize=7.55, ha="center", va="center", linespacing=1.36, zorder=4)
    ak = dict(arrowstyle="-|>,head_width=0.22,head_length=0.3", color="#CBD5E1", lw=1.25)
    ax5.annotate("", xy=(3.42, 3.97), xytext=(3.20, 3.97), arrowprops=ak)
    ax5.annotate("", xy=(6.77, 3.97), xytext=(6.55, 3.97), arrowprops=ak)
    ax5.annotate("", xy=(7.22, 2.20), xytext=(7.22, 3.16),
                 arrowprops=dict(arrowstyle="-|>,head_width=0.22,head_length=0.3", color="#F59E0B", lw=1.2, ls="--"))
    ax5.text(5.0, 0.22, "纯表现层 · 零新增 Harmony 补丁 · 实时配置开关按 ActiveFormId + PaintStage 断点续播",
             color=sub, fontsize=7.25, ha="center")

    out_path.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(out_path, dpi=140, facecolor=bg_fig)
    plt.close(fig)


def main() -> int:
    parser = argparse.ArgumentParser(description="Prepare 8-form phase-locked Imagination Beast Boss BGM stems.")
    parser.add_argument("--force", action="store_true", help="Force full librubberband + ebur128 rebuild.")
    parser.add_argument("--render-audition", type=Path, default=None, help="Export live cross-style morph audition MP3 reels.")
    parser.add_argument("--render-chart", action="store_true", help="Render docs/previews 5-panel sync PNG chart.")
    args = parser.parse_args()

    ensure_masters()

    if not args.force and args.render_audition is None and not args.render_chart and verify_existing_outputs_fast():
        print(
            f"IMAGINATION_BEAST_MUSIC_READY (cached) count=9 "
            f"intro={INTRO_FRAMES}f({INTRO_DUR_SEC:.3f}s) loop={LOOP_FRAMES}f({LOOP_DUR_SEC:.3f}s)"
        )
        return 0

    with tempfile.TemporaryDirectory(prefix="imag_bgm_") as td:
        tmp_dir = Path(td)

        # 1. Process golden reference: 01_starry_night (ZERO time-stretching!)
        ref_spec = FORMS[0]
        ref_raw = load_pcm(MASTERS_DIR / f"{ref_spec.slug}_master.wav")
        ref_eq = apply_style_eq(ref_raw, ref_spec.eq)

        s_loop0 = int(round(T_LOOP_START * SAMPLE_RATE))
        s_intro0 = s_loop0 - INTRO_FRAMES
        intro_pcm = ref_eq[s_intro0:s_loop0].copy()
        r0 = int(round(0.015 * SAMPLE_RATE))
        intro_pcm[:r0] *= (0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, r0)))[:, None]

        # Crisp pre-end crossfade for 01_starry_night loop wrap (keeps 9.093s downbeat untouched on first pass!)
        wrap_xf = int(round(0.110 * SAMPLE_RATE))
        ref_loop = ref_eq[s_loop0 : s_loop0 + LOOP_FRAMES].copy()
        pre_ref = ref_eq[s_loop0 - wrap_xf : s_loop0].copy()
        ref_loop[-wrap_xf:] = eq_power_xfade(ref_loop[-wrap_xf:], pre_ref)

        # Normalize ref_loop to target LUFS (apply identical gain to intro & stinger for zero seam jump!)
        ref_lufs_raw = measure_lufs(ref_loop, tmp_dir)
        ref_gain = 10.0 ** ((ref_spec.target_lufs - ref_lufs_raw) / 20.0)
        intro_pcm = soft_limit(intro_pcm * ref_gain)
        ref_loop = soft_limit(ref_loop * ref_gain)
        starry_full = np.vstack([intro_pcm, ref_loop])
        ref_lufs_final = measure_lufs(ref_loop, tmp_dir)

        # Build DefeatStinger from 01_starry_night [146.051..153.551s] (7.500s, final boom at exact t=3.000s!)
        st_s0 = int(round(T_STINGER_START * SAMPLE_RATE))
        st_len = int(round((T_STINGER_END - T_STINGER_START) * SAMPLE_RATE))
        stinger = ref_eq[st_s0 : min(len(ref_eq), st_s0 + st_len)].copy()
        if len(stinger) < st_len:
            stinger = np.pad(stinger, ((0, st_len - len(stinger)), (0, 0)), mode="constant")
        fi = int(round(0.035 * SAMPLE_RATE))
        fo = int(round(0.280 * SAMPLE_RATE))
        stinger[:fi] *= (0.5 - 0.5 * np.cos(np.linspace(0.0, np.pi, fi)))[:, None]
        stinger[-fo:] *= (0.5 + 0.5 * np.cos(np.linspace(0.0, np.pi, fo)))[:, None]
        stinger = soft_limit(stinger * ref_gain)
        stinger_lufs = measure_lufs(stinger, tmp_dir)

        # Precompute high-res chroma & onset flux of unstretched master (for aligning all 7 variants)
        ref_raw_mono = ref_raw.mean(axis=1)
        _, ref_chroma_c = compute_chroma(ref_raw_mono, hop_s=0.05)
        ref_flux = compute_onset_flux(ref_raw_mono, hop=128)

        OUT_DIR.mkdir(parents=True, exist_ok=True)
        jump0 = write_godot_wav(
            OUT_DIR / ref_spec.out_filename, starry_full, ref_spec.uid_prefix,
            loop=True, loop_begin=INTRO_FRAMES, loop_end=-1,
        )
        pk0 = 20.0 * np.log10(float(np.max(np.abs(starry_full))) + 1e-12)
        rms0 = 20.0 * np.log10(float(np.sqrt(np.mean(ref_loop ** 2))) + 1e-12)
        print(
            f"  {ref_spec.out_filename:38s} LOOP dur={len(starry_full)/SAMPLE_RATE:7.3f}s "
            f"(intro={INTRO_FRAMES}f + loop={LOOP_FRAMES}f) lufs={ref_lufs_final:5.1f} rms={rms0:5.1f} "
            f"pk={pk0:5.1f} jump={jump0} [REF 0% stretch]"
        )

        loops: dict[str, np.ndarray] = {"starry_night": ref_loop}
        warp_infos: dict[str, dict] = {}
        report_rows: list[dict] = [{
            "slug": ref_spec.slug, "style_id": "starry_night", "cn_name": ref_spec.cn_name,
            "filename": ref_spec.out_filename, "color": ref_spec.color,
            "lufs": ref_lufs_final, "rms_db": rms0, "peak_db": pk0,
            "cos_sim": 1.0, "cent_r": 1.0, "med_err_ms": 0.0, "p90_err_ms": 0.0,
            "ratio_min": 1.0, "ratio_max": 1.0, "ratio_mean": 1.0,
        }]

        # 2. Warp, EQ, LUFS-match, and verify all 7 style variants
        for spec in FORMS[1:]:
            vpcm = load_pcm(MASTERS_DIR / f"{spec.slug}_master.wav")
            warped, winfo = warp_variant_to_master(spec, vpcm, ref_chroma_c, ref_flux, tmp_dir)
            eqed = apply_style_eq(warped, spec.eq)
            raw_lufs = measure_lufs(eqed, tmp_dir)
            eqed = soft_limit(eqed * (10.0 ** ((spec.target_lufs - raw_lufs) / 20.0)))
            fin_lufs = measure_lufs(eqed, tmp_dir)
            assert len(eqed) == LOOP_FRAMES, f"Frame mismatch for {spec.slug}: {len(eqed)} != {LOOP_FRAMES}"

            jump = write_godot_wav(
                OUT_DIR / spec.out_filename, eqed, spec.uid_prefix,
                loop=True, loop_begin=0, loop_end=-1,
            )
            acc = measure_sync_accuracy(ref_loop, eqed)
            pk = 20.0 * np.log10(float(np.max(np.abs(eqed))) + 1e-12)
            rms = 20.0 * np.log10(float(np.sqrt(np.mean(eqed ** 2))) + 1e-12)
            print(
                f"  {spec.out_filename:38s} LOOP dur={len(eqed)/SAMPLE_RATE:7.3f}s ({LOOP_FRAMES}f) "
                f"lufs={fin_lufs:5.1f} rms={rms:5.1f} pk={pk:5.1f} "
                f"ratio=[{winfo['ratio_min']:.3f}..{winfo['ratio_max']:.3f}] "
                f"sim={acc['cos_sim']:.3f} med_err={acc['med_err_ms']:4.1f}ms p90={acc['p90_err_ms']:4.1f}ms jump={jump}"
            )
            loops[spec.style_id] = eqed
            warp_infos[spec.style_id] = winfo
            report_rows.append({
                "slug": spec.slug, "style_id": spec.style_id, "cn_name": spec.cn_name,
                "filename": spec.out_filename, "color": spec.color,
                "lufs": fin_lufs, "rms_db": rms, "peak_db": pk,
                **acc,
                "ratio_min": winfo["ratio_min"], "ratio_max": winfo["ratio_max"], "ratio_mean": winfo["ratio_mean"],
                "ridge_splices_loop_sec": winfo["ridge_splices_loop_sec"],
            })

        # 3. Write DefeatStinger (one-shot)
        st_jump = write_godot_wav(
            OUT_DIR / STINGER_FILENAME, stinger, "ibds",
            loop=False, loop_begin=0, loop_end=-1,
        )
        st_pk = 20.0 * np.log10(float(np.max(np.abs(stinger))) + 1e-12)
        st_rms = 20.0 * np.log10(float(np.sqrt(np.mean(stinger ** 2))) + 1e-12)
        print(
            f"  {STINGER_FILENAME:38s} ONCE dur={len(stinger)/SAMPLE_RATE:7.3f}s ({len(stinger)}f) "
            f"lufs={stinger_lufs:5.1f} rms={st_rms:5.1f} pk={st_pk:5.1f} jump={st_jump} [hit@3.000s]"
        )
        report_rows.append({
            "slug": "09_stinger", "style_id": "defeat_stinger", "cn_name": "终结尾奏",
            "filename": STINGER_FILENAME, "color": "#F43F5E",
            "lufs": stinger_lufs, "rms_db": st_rms, "peak_db": st_pk,
            "cos_sim": 1.0, "cent_r": 1.0, "med_err_ms": 0.0, "p90_err_ms": 0.0,
        })

        MANIFEST_PATH.write_text(
            json.dumps({"signature": compute_input_signature(), "stems": report_rows}, indent=2, ensure_ascii=False),
            encoding="utf-8",
        )
        print(f"IMAGINATION_BEAST_MUSIC_READY count=9 intro={INTRO_FRAMES}f({INTRO_DUR_SEC:.3f}s) loop={LOOP_FRAMES}f({LOOP_DUR_SEC:.3f}s)")

        if args.render_audition is not None:
            render_audition_reels(args.render_audition, loops, starry_full, stinger, tmp_dir)
            print(f"AUDITION_REELS_WRITTEN dir={args.render_audition}")

        if args.render_chart:
            render_chart(report_rows, warp_infos, ref_loop, CHART_PATH)
            print(f"CHART_WRITTEN path={CHART_PATH}")

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
